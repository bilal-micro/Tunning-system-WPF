using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.WPF.ViewModels
{
    internal class LoginViewModel : ViewModelBase
    {
        private static LoginViewModel currentView { get; set; }

        public static LoginViewModel GetInstance()
        {
            if (currentView == null)
            {
                currentView = new LoginViewModel();
            }
            return currentView;
        }
    }
}
