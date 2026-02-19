using Caliburn.Micro;
using System;
using System.ComponentModel.Composition;
using VisualComponents.Create3D;
using VisualComponents.UX.Shared;
using VisualComponents.UX.Ribbon;


namespace ExamplePlugin
{
    [Export(typeof(IRibbonGroup))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    internal class ExampleRibbonGroup : RibbonGroupBase
    {
        public static string ID { get; set; }

        [ImportingConstructor]
        public ExampleRibbonGroup([Import] ILocalizationService localizationService)
            : base(localizationService)
        {
            ID = Id;
        }

        public override string Header
        {
            get { return "Button group"; }
        }

        public override string Icon
        {
            get { return ""; }
        }

        public override string Id
        {
            get { return "ExampleRibbonGroup"; }
        }

    }
}
