using Client.WPF.state.Navigator;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using Client.WPF.ViewModels;

namespace Client.WPF.Commands
{
    internal class UpadteCurrentViewModelCommand : ICommand
    {
        public event EventHandler CanExecuteChanged;
        private INavigator _navigator;

        public UpadteCurrentViewModelCommand(INavigator navigator)
        {
            _navigator = navigator;
        }
        public bool CanExecute(object parameter)
        {
            return true;
        }

        public void Execute(object parameter)
        {
            if (parameter is ViewType)
            {
                ViewType viewType = (ViewType)parameter;
                switch (viewType)
                {
                    case ViewType.New:
                        _navigator._CurrentViewModel = NewViewModel.GetInstance();
                        break;
                    case ViewType.HEXView:
                        _navigator._CurrentViewModel =  HexViewModel.GetInstance();
                        break;
                    case ViewType.Plot:
                        _navigator._CurrentViewModel =  PlotViewModel.GetInstance();
                        break;
                    case ViewType.Solution:
                        _navigator._CurrentViewModel =  solutionsViewModel.GetInstance();
                        break;
                    case ViewType.Map:
                        _navigator._CurrentViewModel =  MapViewModel.GetInstance();
                        break;
                    case ViewType.DTC:
                        _navigator._CurrentViewModel =  DTCViewModel.GetInstance();
                        break;
                    case ViewType.Login:
                        _navigator._CurrentViewModel =  LoginViewModel.GetInstance();
                        break;
                }
            }
        }
    }
}
