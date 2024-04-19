using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.WPF.ViewModels
{
    internal class MapViewModel : ViewModelBase
    {
        private static MapViewModel currentView
        {
            get; set;
        }
        public static MapViewModel GetInstance()
        {
            if (currentView == null)
            {
                currentView = new MapViewModel();
            }
            return currentView;
        }
    }
}
