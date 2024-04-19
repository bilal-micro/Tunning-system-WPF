using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.WPF.ViewModels
{
    internal class HexViewModel : ViewModelBase
    {
        private static HexViewModel currentView { get; set; }

        public static HexViewModel GetInstance()
        {
            if (currentView == null)
            {
                currentView = new HexViewModel();
            }
            return currentView;
        }
    }
}
