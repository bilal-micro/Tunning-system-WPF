using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.WPF.ViewModels
{
    internal class solutionsViewModel : ViewModelBase
    {
        private static solutionsViewModel currentView { get; set; }

        public static solutionsViewModel GetInstance()
        {
            if (currentView == null)
            {
                currentView = new solutionsViewModel();
            }
            return currentView;
        }
    }
}
