using Caliburn.Micro;
using System;
using System.Windows;
using System.ComponentModel.Composition;
using System.Diagnostics;
using VisualComponents.Create3D;
using VisualComponents.UX.Shared;


namespace ExamplePlugin
{
    [Export(typeof(IActionItem))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    internal class Button1Control : ActionItem
    {
        public static string ID { get; set; }
        private IDockAwareWindowManager _DockAwareWindowManager;
        private Window1.Window1ViewModel Window1;

        public Button1Control()
            : base("ExampleButton1Control", "Open window", "rTileView", null, MenuTools.ButtonTool, true, true)
        {
            ID = Id;
            this.ToolTipVisibility = Visibility.Visible;
            this.ToolTipHeader = "Open window";
            this.ToolTipFooter = "Opens the window";
            _DockAwareWindowManager = IoC.Get<IDockAwareWindowManager>();
        }

        public override void Execute()
        {
            if (Window1 == null)
            {
                Window1 = new Window1.Window1ViewModel();
                _DockAwareWindowManager.ShowFloatingWindow("PointControlWindow", Window1);
            }
            else
            {
                if (!Window1.IsVisible)
                {
                    _DockAwareWindowManager.SetScreenVisibility(Window1, true, true);
                }
            }
        }

    }
}
