using System.Windows.Input;
using Client.WPF.ViewModels;

namespace Client.WPF.state.Navigator
{
    internal interface INavigator
    {
        ViewModelBase CurrentViewModel { get; set; }

        ICommand UpadteCurrentViwModelCommand { get; }
    }
}
