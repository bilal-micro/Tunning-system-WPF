using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.WPF.ViewModels
{
    internal class PlotViewModel : ViewModelBase
    {
        private static PlotViewModel currentView { get; set; }

        public static PlotViewModel GetInstance()
        {
            if (currentView == null)
            {
                currentView = new PlotViewModel();
            }
            return currentView;
        }
    }
}
