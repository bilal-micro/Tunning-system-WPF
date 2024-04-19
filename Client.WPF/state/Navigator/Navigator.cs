using Client.WPF.Commands;
using Client.WPF.Models;
using Client.WPF.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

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
    }
    internal class Navigator : ObservableObject, INavigator
    {
        public ViewModelBase CurrentViewModel { get; set; }
        public ViewModelBase _CurrentViewModel
        {
            get { return CurrentViewModel; }
            set
            {
                CurrentViewModel = value;
                OnPropertyChanged(nameof(CurrentViewModel));
            }
        }
        public ICommand UpadteCurrentViwModelCommand => new UpadteCurrentViewModelCommand(this);


    }
}
