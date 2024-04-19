using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.WPF.ViewModels
{
    internal class DTCViewModel : ViewModelBase
    {
        private static DTCViewModel currentView { get; set; }

        public static DTCViewModel GetInstance()
        {
            if (currentView == null)
            {
                currentView = new DTCViewModel();
            }
            return currentView;
        }
    }
}
