using Menu.Remix.MixedUI;

namespace RoomCounter
{
    public class Settings : OptionInterface
    {
        static Settings instance;
        public static Settings Get() { return instance ?? (instance = new Settings()); }
        public static Configurable<bool> ShowRooms, ShowPercentage, ShowGoldnuts, RoomsLeft, AlwaysShow, HideTrophies, UseOldProgress;

        public Settings()
        {
            ShowRooms = config.Bind("showRooms", true, (ConfigurableInfo)null);
            ShowPercentage = config.Bind("showPercentage", true, (ConfigurableInfo)null);
            ShowGoldnuts = config.Bind("showGoldnuts", true, (ConfigurableInfo)null);
            RoomsLeft = config.Bind("roomsLeft", false, (ConfigurableInfo)null);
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
                new OpLabel(20f, 510f, "On the map", false),
                new OpCheckBox(ShowRooms, 20f, 475f), new OpLabel(55f, 478f, "Show rooms", false),
                new OpCheckBox(ShowPercentage, 20f, 440f), new OpLabel(55f, 443f, "Show percentage", false),
                new OpCheckBox(ShowGoldnuts, 20f, 405f), new OpLabel(55f, 408f, "Show goldnuts", false),
                new OpLabel(20f, 360f, "More options", false),
                new OpCheckBox(RoomsLeft, 20f, 325f), new OpLabel(55f, 328f, "Show how many rooms are left, instead of how many you visited", false),
                new OpCheckBox(AlwaysShow, 20f, 290f), new OpLabel(55f, 293f, "Always show the counters (off: only while the map is open)", false),
                new OpCheckBox(UseOldProgress, 20f, 255f), new OpLabel(55f, 258f, "Also count rooms you visited before installing this mod", false),
                new OpCheckBox(HideTrophies, 20f, 220f), new OpLabel(55f, 223f, "Put goldnuts in the world (off: none appear, the ones you ate stay counted)", false));
        }
    }
}
