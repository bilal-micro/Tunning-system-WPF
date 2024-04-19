using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.WPF.ViewModels
{
    internal class NewViewModel : ViewModelBase
    {
        private static NewViewModel currentView { get; set; }

        public static NewViewModel GetInstance()
        {
            if (currentView == null)
            {
                currentView = new NewViewModel();
            }
            return currentView;
        }
    }
}
