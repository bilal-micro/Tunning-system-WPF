using System;
using System.Windows.Input;
using Client.WPF.state.Navigator;
using Client.WPF.ViewModels;

namespace Client.WPF.Commands
{
    internal class UpadteCurrentViewModelCommand : ICommand
    {
        private readonly INavigator _navigator;

        public UpadteCurrentViewModelCommand(INavigator navigator)
        {
            _navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
        }

        public event EventHandler CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object parameter)
        {
            return true;
        }

        public void Execute(object parameter)
        {
            if (!(parameter is ViewType))
            {
                return;
            }

            var viewType = (ViewType)parameter;
            switch (viewType)
            {
                case ViewType.Solution:
                    _navigator.CurrentViewModel = solutionsViewModel.GetInstance();
                    break;
                case ViewType.DTC:
                    _navigator.CurrentViewModel = DTCViewModel.GetInstance();
                    break;
                case ViewType.Login:
                    _navigator.CurrentViewModel = LoginViewModel.GetInstance();
                    break;
                case ViewType.New:
                case ViewType.HEXView:
                case ViewType.Plot:
                case ViewType.Map:
                case ViewType.Website:
                case ViewType.View3D:
                    _navigator.CurrentViewModel = null;
                    break;
            }
        }
    }
}
