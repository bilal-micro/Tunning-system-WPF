using System.Windows.Input;
using Client.WPF.Commands;
using Client.WPF.Models;
using Client.WPF.ViewModels;

namespace Client.WPF.state.Navigator
{
    public enum ViewType
    {
        New,
        HEXView,
        Plot,
        Solution,
        Map,
        DTC,
        Login,
        Website,
        View3D,
    }

    internal class Navigator : ObservableObject, INavigator
    {
        private ViewModelBase _currentViewModel;
        private readonly ICommand _updateCurrentViewModelCommand;

        public Navigator()
        {
            _updateCurrentViewModelCommand = new UpadteCurrentViewModelCommand(this);
        }

        public ViewModelBase CurrentViewModel
        {
            get => _currentViewModel;
            set
            {
                if (ReferenceEquals(_currentViewModel, value))
                {
                    return;
                }

                _currentViewModel = value;
                OnPropertyChanged(nameof(CurrentViewModel));
            }
        }

        public ICommand UpadteCurrentViwModelCommand => _updateCurrentViewModelCommand;
    }
}
