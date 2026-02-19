using Caliburn.Micro;
using System;
using System.ComponentModel.Composition;
using VisualComponents.Create3D;
using VisualComponents.UX.Shared;
using RoboticsShared;


namespace ExamplePlugin
{
    [Export(typeof(IActionItem))]
    public class ExampleActionItem : ActionItem
    {
        [ImportingConstructor]
        ExampleActionItem() : base("ExampleActionItem")
        {
            RoUtils.Application.InitializedChanged += applicationInitialized;
        }

        private void applicationInitialized(object sender, EventArgs e)
        {
            if (RoUtils.Application.Initialized)
            {
                registerRibbonGroup("ExampleRibbonGroup", "VcTabTeach");
                registerControl("ExampleButton1Control", "VcTabTeach/ExampleRibbonGroup", 0);
            }
        }

        private void registerRibbonGroup(string RibbonGroupId, string RibbonTabId)
        {
            UXSiteSetup NewRibbonGroup = new UXSiteSetup()
            {
                UXSiteIdPath = RibbonTabId + "/" + RibbonGroupId,
                UXSiteType = UXSiteType.RibbonGroup
            };
            IoC.Get<IUXConfiguration>().RegisterSite(NewRibbonGroup);
        }

        private void registerControl(string ControlId, string SiteId, int Index)
        {
            ICommandRegistry CmdReg = IoC.Get<ICommandRegistry>();
            IActionItem ActionItem = CmdReg.FindItem(ControlId);
            UXSiteSetup Site = new UXSiteSetup()
            {
                UXSiteIdPath = SiteId,
                EntryId = ControlId
            };
            CmdReg.RegisterActionItem(ActionItem, Site, Index);
        }

    }
}
