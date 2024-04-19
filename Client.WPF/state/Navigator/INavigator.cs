using Client.WPF.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Client.WPF.state.Navigator
{
    internal interface INavigator
    {
        ViewModelBase CurrentViewModel { get; set; }
        ViewModelBase _CurrentViewModel { get; set; }
        ICommand UpadteCurrentViwModelCommand { get; }
    }
}
