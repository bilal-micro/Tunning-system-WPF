using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Client.DTC.Services;
using Client.Domain.Models;
using Client.Domain.Models.DTC;
using Client.Domain.Services;

namespace Client.WPF.ViewModels
{
    internal class DTCViewModel : ViewModelBase
    {
        private static readonly string[] FilePropertyNames =
        {
            nameof(HasFileLoaded), nameof(HasMatchedProfile), nameof(ProfileStatusText),
            nameof(VendorDisplay), nameof(FamilyDisplay), nameof(MatchedProfileIdDisplay),
            nameof(FormatDisplay), nameof(HardwareIdDisplay), nameof(SoftwareIdDisplay),
            nameof(FileNameDisplay), nameof(FileSizeDisplay)
        };

        private static readonly string[] SelectionPropertyNames =
        {
            nameof(SelectedCode), nameof(SelectedDescription), nameof(SelectedSeverity),
            nameof(SelectedOffsetText), nameof(SelectedRawValueHex), nameof(SelectedEnabled),
            nameof(SelectedMasked), nameof(SelectedEnabledText), nameof(SelectedMaskedText),
            nameof(HasSelection), nameof(ShowNoSelectionHint)
        };

        private static DTCViewModel currentView;

        private readonly IDtcService _dtcService;
        private readonly IEcuFileParser _ecuFileParser;
        private readonly Func<string> _filePicker;
        private readonly RelayCommand _loadFileCommand;
        private readonly RelayCommand _previewStubCommand;
        private readonly RelayCommand _toggleEnabledCommand;

        private List<DTCItem> _items = new List<DTCItem>();
        private DTCItem _selectedItem;
        private CancellationTokenSource _loadCts;
        private bool _isLoading;
        private string _errorMessage = string.Empty;

        public static DTCViewModel GetInstance()
        {
            return currentView ?? (currentView = new DTCViewModel());
        }

        public DTCViewModel() : this(new Tool(), new EcuBinaryParser(), null)
        {
        }

        internal DTCViewModel(IDtcService dtcService, IEcuFileParser ecuFileParser = null, Func<string> filePicker = null)
        {
            _dtcService = dtcService ?? throw new ArgumentNullException(nameof(dtcService));
            _ecuFileParser = ecuFileParser ?? new EcuBinaryParser();
            _filePicker = filePicker ?? PickFile;

            FileInfo = new EcuFileInfo();
            Table = new DTCTable(FileInfo, new List<DTCItem>());
            _loadFileCommand = new RelayCommand(OnLoadFileRequested, p => !IsLoading);
            _previewStubCommand = new RelayCommand(OnPreviewStubRequested, p => !IsLoading);
            _toggleEnabledCommand = new RelayCommand(OnToggleEnabledRequested, p => !IsLoading && Table != null);

            LoadFileCommand = _loadFileCommand;
            PreviewStubCommand = _previewStubCommand;
            ToggleEnabledCommand = _toggleEnabledCommand;
            ClearErrorCommand = new RelayCommand(p => ErrorMessage = string.Empty);
        }

        public EcuFileInfo FileInfo { get; private set; }

        public DTCTable Table { get; private set; }

        public IReadOnlyList<DTCItem> Items => _items;

        public ICommand LoadFileCommand { get; }

        public ICommand PreviewStubCommand { get; }

        public ICommand ToggleEnabledCommand { get; }

        public ICommand ClearErrorCommand { get; }

        public DTCItem SelectedItem
        {
            get { return _selectedItem; }
            set
            {
                if (ReferenceEquals(_selectedItem, value))
                {
                    return;
                }
                _selectedItem = value;
                OnPropertyChanged(nameof(SelectedItem));
                Notify(SelectionPropertyNames);
            }
        }

        public bool IsLoading
        {
            get { return _isLoading; }
            private set
            {
                if (_isLoading == value)
                {
                    return;
                }
                _isLoading = value;
                Notify(nameof(IsLoading), nameof(ShowEmptyState));
                _loadFileCommand.RaiseCanExecuteChanged();
                _previewStubCommand.RaiseCanExecuteChanged();
                _toggleEnabledCommand.RaiseCanExecuteChanged();
            }
        }

        public string ErrorMessage
        {
            get { return _errorMessage; }
            private set
            {
                var next = value ?? string.Empty;
                if (string.Equals(_errorMessage, next, StringComparison.Ordinal))
                {
                    return;
                }
                _errorMessage = next;
                Notify(nameof(ErrorMessage), nameof(HasError));
            }
        }

        public bool HasError => !string.IsNullOrWhiteSpace(_errorMessage);

        public bool HasItems => _items.Count > 0;

        public bool ShowEmptyState => !HasItems && !IsLoading;

        public bool ShowNoSelectionHint => HasItems && !HasSelection;

        public int TotalCount => _items.Count;

        public int EnabledCount => _items.Count(item => item != null && item.Enabled);

        public int MaskedCount => _items.Count(item => item != null && item.Masked);

        public bool HasFileLoaded => FileInfo != null && !string.IsNullOrWhiteSpace(FileInfo.FileName);

        public bool HasMatchedProfile => FileInfo != null && !string.IsNullOrWhiteSpace(FileInfo.Vendor);

        public string ProfileStatusText => HasMatchedProfile ? "Profile matched" : "No profile matched";

        public string VendorDisplay => DisplayOrDash(FileInfo != null ? FileInfo.Vendor : null);

        public string FamilyDisplay => DisplayOrDash(FileInfo != null ? FileInfo.Family : null);

        public string MatchedProfileIdDisplay => DisplayOrDash(FileInfo != null ? FileInfo.MatchedProfileId : null);

        public string FormatDisplay => DisplayOrDash(FileInfo != null ? FileInfo.Format : null);

        public string HardwareIdDisplay => DisplayOrDash(FileInfo != null ? FileInfo.HardwareId : null);

        public string SoftwareIdDisplay => DisplayOrDash(FileInfo != null ? FileInfo.SoftwareId : null);

        public string FileNameDisplay => HasFileLoaded ? FileInfo.FileName : "No file loaded";

        public string FileSizeDisplay => HasFileLoaded ? FormatSize(FileInfo.SizeBytes) : "—";

        public bool HasSelection => _selectedItem != null;

        public string SelectedCode => _selectedItem != null ? _selectedItem.Code : string.Empty;

        public string SelectedDescription
        {
            get
            {
                if (_selectedItem == null || _selectedItem.Name == null || string.IsNullOrWhiteSpace(_selectedItem.Name.Description))
                {
                    return "—";
                }
                return _selectedItem.Name.Description;
            }
        }

        public string SelectedSeverity
        {
            get
            {
                if (_selectedItem == null || _selectedItem.Name == null || string.IsNullOrWhiteSpace(_selectedItem.Name.Severity))
                {
                    return "—";
                }
                return _selectedItem.Name.Severity;
            }
        }

        public string SelectedOffsetText => _selectedItem != null ? FormatOffset(_selectedItem.Offset) : "—";

        public string SelectedRawValueHex => _selectedItem != null ? FormatRawValue(_selectedItem.RawValue) : "—";

        public bool SelectedEnabled => _selectedItem != null && _selectedItem.Enabled;

        public bool SelectedMasked => _selectedItem != null && _selectedItem.Masked;

        public string SelectedEnabledText => _selectedItem == null ? "—" : (SelectedEnabled ? "Enabled" : "Disabled");

        public string SelectedMaskedText => _selectedItem == null ? "—" : (SelectedMasked ? "Masked" : "Unmasked");

        private async void OnLoadFileRequested(object parameter)
        {
            await LoadFromPickerAsync();
        }

        private void OnPreviewStubRequested(object parameter)
        {
            PreviewStub();
        }

        private void OnToggleEnabledRequested(object parameter)
        {
            ToggleEnabled(parameter);
        }

        private async Task LoadFromPickerAsync()
        {
            if (IsLoading)
            {
                return;
            }

            string path;
            try
            {
                path = _filePicker != null ? _filePicker() : null;
            }
            catch (Exception ex)
            {
                ErrorMessage = "Unable to open file picker: " + ex.Message;
                return;
            }

            if (!string.IsNullOrWhiteSpace(path))
            {
                await LoadFileAsync(path);
            }
        }

        private async Task LoadFileAsync(string path)
        {
            CancelPendingLoad();
            var cts = new CancellationTokenSource();
            _loadCts = cts;
            var token = cts.Token;
            IsLoading = true;
            ErrorMessage = string.Empty;

            try
            {
                var info = await _ecuFileParser.ParseAsync(path, token);
                var table = await _dtcService.ParseAsync(info, token);
                if (!token.IsCancellationRequested)
                {
                    ApplyTable(info, table, null);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    ErrorMessage = "Unable to load ECU file: " + ex.Message;
                }
            }
            finally
            {
                if (ReferenceEquals(_loadCts, cts))
                {
                    _loadCts = null;
                }
                if (!token.IsCancellationRequested)
                {
                    IsLoading = false;
                }
                cts.Dispose();
            }
        }

        private void CancelPendingLoad()
        {
            var cts = _loadCts;
            if (cts == null)
            {
                return;
            }
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private void PreviewStub()
        {
            CancelPendingLoad();
            ErrorMessage = string.Empty;
            var info = new EcuFileInfo { FileName = "Stub Preview", Format = "Unknown" };
            ApplyTable(info, _dtcService.BuildStubTable(info), null);
        }

        private void ToggleEnabled(object parameter)
        {
            var target = parameter as DTCItem ?? SelectedItem;
            if (target == null || Table == null)
            {
                return;
            }

            var code = target.Code;
            var updated = _dtcService.SetEnabled(Table, code, !target.Enabled);
            if (updated != null)
            {
                ApplyTable(updated.FileInfo ?? FileInfo, updated, code);
            }
        }

        private void ApplyTable(EcuFileInfo info, DTCTable table, string preferredCode)
        {
            FileInfo = info ?? new EcuFileInfo();
            Table = table ?? new DTCTable(FileInfo, new List<DTCItem>());
            _items = Table.Items != null ? new List<DTCItem>(Table.Items) : new List<DTCItem>();

            Notify(nameof(FileInfo), nameof(Table), nameof(Items), nameof(HasItems), nameof(ShowEmptyState),
                nameof(TotalCount), nameof(EnabledCount), nameof(MaskedCount));
            Notify(FilePropertyNames);

            DTCItem selection = null;
            if (!string.IsNullOrWhiteSpace(preferredCode))
            {
                selection = Table.FindByCode(preferredCode);
            }
            if (selection == null && _items.Count > 0)
            {
                selection = _items[0];
            }
            SelectedItem = selection;
            OnPropertyChanged(nameof(ShowNoSelectionHint));
        }

        private void Notify(params string[] propertyNames)
        {
            if (propertyNames == null)
            {
                return;
            }
            foreach (var name in propertyNames)
            {
                OnPropertyChanged(name);
            }
        }

        private static string PickFile()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Select ECU binary",
                Filter = "ECU binary files (*.bin)|*.bin|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        private static string DisplayOrDash(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
        }

        private static string FormatOffset(long? offset)
        {
            return offset.HasValue ? "0x" + offset.Value.ToString("X", CultureInfo.InvariantCulture) : "—";
        }

        private static string FormatRawValue(byte[] rawValue)
        {
            return rawValue == null || rawValue.Length == 0 ? "—" : BitConverter.ToString(rawValue).Replace("-", " ");
        }

        private static string FormatSize(long sizeBytes)
        {
            if (sizeBytes <= 0)
            {
                return "0 B";
            }
            if (sizeBytes < 1024)
            {
                return sizeBytes.ToString(CultureInfo.InvariantCulture) + " B";
            }
            var kb = sizeBytes / 1024.0;
            if (kb < 1024)
            {
                return kb.ToString("0.##", CultureInfo.InvariantCulture) + " KB";
            }
            return (kb / 1024.0).ToString("0.##", CultureInfo.InvariantCulture) + " MB";
        }

        private sealed class RelayCommand : ICommand
        {
            private readonly Action<object> _execute;
            private readonly Predicate<object> _canExecute;

            public RelayCommand(Action<object> execute, Predicate<object> canExecute = null)
            {
                _execute = execute ?? throw new ArgumentNullException(nameof(execute));
                _canExecute = canExecute;
            }

            public event EventHandler CanExecuteChanged;

            public bool CanExecute(object parameter)
            {
                return _canExecute == null || _canExecute(parameter);
            }

            public void Execute(object parameter)
            {
                if (CanExecute(parameter))
                {
                    _execute(parameter);
                }
            }

            public void RaiseCanExecuteChanged()
            {
                var handler = CanExecuteChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }
    }
}
