using Menu.Remix.MixedUI;
using UnityEngine;

namespace RoomCounter
{
    public class Settings : OptionInterface
    {
        static Settings instance;
        public static Settings Get() { return instance ?? (instance = new Settings()); }
        public static Configurable<string> Mode;
        public static Configurable<bool> AlwaysShow, HideTrophies, UseOldProgress;
        static readonly string[] Modes = { "Count and percentage", "Count only", "Percentage only", "Rooms left" };

        public Settings()
        {
            Mode = config.Bind("mode", Modes[0], new ConfigAcceptableList<string>(Modes));
            AlwaysShow = config.Bind("alwaysShow", false, (ConfigurableInfo)null);
            HideTrophies = config.Bind("hideTrophies", true, (ConfigurableInfo)null);
            UseOldProgress = config.Bind("useOldProgress", true, (ConfigurableInfo)null);
        }

        public override void Initialize()
        {
            base.Initialize();
            var tab = new OpTab(this, "Explorer Spirit");
            Tabs = new[] { tab };
            tab.AddItems(
                new OpLabel(20f, 550f, "Explorer Spirit", true),
                new OpCheckBox(AlwaysShow, 20f, 450f), new OpLabel(55f, 453f, "Always show it (off: only while the map is open)", false),
                new OpCheckBox(UseOldProgress, 20f, 410f), new OpLabel(55f, 413f, "Also count rooms you visited before installing this mod", false),
                new OpCheckBox(HideTrophies, 20f, 370f), new OpLabel(55f, 373f, "Hide 8 to 12 goldnuts to eat in every region", false),
                new OpLabel(20f, 503f, "Show", false),
                new OpComboBox(Mode, new Vector2(70f, 500f), 180f, Modes));
        }
    }
}
