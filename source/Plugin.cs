using System;
using System.Collections.Generic;
using BepInEx;
using UnityEngine;

namespace RoomCounter
{
#if DEV
    // Loaded from BepInEx/scripts with F6. Takes over from whichever copy is running.
    [BepInPlugin(ID + ".dev", "Explorer Spirit (dev)", "0.9.2")]
#else
    [BepInPlugin(ID, "Explorer Spirit", "0.9.2")]
#endif
    public class Plugin : BaseUnityPlugin
    {
        public const string ID = "nadav.roomcounter";
        static bool ready;

        public static BepInEx.Logging.ManualLogSource Log;

        public void OnEnable()
        {
            Log = Logger;
#if DEV
            TakeOver();
            On.SaveState.GetSaveStateDenToUse += (orig, self) =>
                tour != null && tourAt >= 0 && tourAt < tour.Count ? tour[tourAt] : orig(self);
#endif
            On.HUD.HUD.InitSinglePlayerHud += (orig, hud, cam) =>
            {
                orig(hud, cam);
                hud.AddPart(new CounterPart(hud));
                Log.LogInfo("Counter added to the HUD");
            };
            On.Player.Grabability += (orig, self, obj) =>
                obj is Trophy ? Player.ObjectGrabability.OneHand : orig(self, obj);
            // Swallowed, it would end up in the save.
            On.Player.CanBeSwallowed += (orig, self, obj) => !(obj is Trophy) && orig(self, obj);
            // Scavengers collect rocks, but the goldnuts are for you.
            On.ScavengerAI.CollectScore_PhysicalObject_bool += (orig, self, obj, filtered) => obj is Trophy ? 0 : orig(self, obj, filtered);
            On.ScavengerAI.WeaponScore += (orig, self, obj, pickup, melee) => obj is Trophy ? 0 : orig(self, obj, pickup, melee);
            On.Player.GrabUpdate += (orig, self, eu) =>
            {
                // The game refuses food on a full stomach. Gold fills nothing, so always allow it.
                bool room = Holds(self) && self.FoodInStomach >= self.MaxFoodInStomach;
                if (room) self.slugcatStats.maxFood++;
                try { orig(self, eu); }
                finally { if (room) self.slugcatStats.maxFood--; }
            };
            On.RainWorld.OnModsInit += (orig, self) =>
            {
                try { orig(self); }
                finally
                {
                    if (!ready)
                    {
                        ready = true;
                        try
                        {
                            MachineConnector.SetRegisteredOI(ID, Settings.Get());
                            Log.LogInfo("Settings registered");
                        }
                        catch (Exception e) { Log.LogError(e); }
                    }
                }
            };
        }

        // Taking our hooks out again lets a new build replace this one while the game runs.
        public void OnDisable()
        {
            MonoMod.RuntimeDetour.HookGen.HookEndpointManager.RemoveAllOwnedBy(typeof(Plugin).Assembly);
        }

#if DEV
        AbstractRoom target;
        int next;
        bool goldToo;

        // F7 jumps to the next room with gold in it.
        public void Update()
        {
            var world = FindObjectOfType<RainWorld>();
            var game = world == null || world.processManager == null ? null : world.processManager.currentMainLoop as RainWorldGame;
            if (Input.GetKeyDown(KeyCode.F8)) { tour = tour == null ? new List<string>() : null; tourAt = -1; Log.LogInfo("Tour " + (tour != null)); }
            if (tour != null && game != null && game.IsStorySession) Tour(game);
            if (game == null || !game.IsStorySession || game.pauseMenu != null || game.Players.Count == 0) { target = null; return; }
            var player = game.Players[0].realizedCreature as Player;
            if (player == null || player.room == null) return;
            if (Input.GetKeyDown(KeyCode.F7))
            {
                List<string> save = game.GetStorySession.saveState.deathPersistentSaveData.unrecognizedSaveStrings;
                List<string> hidden = RoomLog.TrophyRooms.Read(save, game.world.name);
                if (hidden.Count == 0) return;
                target = game.world.GetAbstractRoom(hidden[next++ % hidden.Count]);
                Log.LogInfo("Jumping to " + (target == null ? "nothing" : target.name));
            }
            if (Input.GetKeyDown(KeyCode.F9))
            {
                // To the region's first shelter, with that region's first gold dropped beside us there.
                foreach (AbstractRoom r in game.world.abstractRooms) if (r.shelter && (target == null || r.realizedRoom != null)) target = r;
                player.AddFood(player.slugcatStats.foodToHibernate);
                goldToo = true;
                Log.LogInfo("To shelter " + target.name);
            }
            if (Input.GetKeyDown(KeyCode.F11) && player.room.shelterDoor != null)
            {
                // The game breaks a shelter for some cycles; not while testing.
                game.world.brokenShelters[player.room.abstractRoom.shelterIndex] = false;
                Log.LogInfo("Closing the shelter, holding " + Holds(player));
                player.room.shelterDoor.Close();
            }
            if (Input.GetKeyDown(KeyCode.F10))
                foreach (ShortcutData way in player.room.shortcuts)
                    if (way.shortCutType == ShortcutData.Type.RoomExit)
                    {
                        player.enteringShortCut = way.StartTile;
                        Log.LogInfo("Leaving " + player.room.abstractRoom.name + " holding " + Holds(player));
                        break;
                    }
            if (target == null) return;
            if (target.realizedRoom == null) target.RealizeRoom(game.world, game);
            Room room = target.realizedRoom;
            if (room == null || !room.ReadyForPlayer || !room.readyForAI) return;
            int seed = TrophyMath.Seed(game.GetStorySession.saveState.seed, target.name);
            Vector2 spot = Trophy.FindSpot(room, seed);
            if (player.room != room)
            {
                player.abstractCreature.Move(room.GetWorldCoordinate(spot));
                player.PlaceInRoom(room);
                player.abstractCreature.ChangeRooms(room.GetWorldCoordinate(spot));
            }
            foreach (BodyChunk chunk in player.bodyChunks) chunk.HardSetPosition(spot);
            game.cameras[0].virtualMicrophone.AllQuiet();
            game.cameras[0].MoveCamera(room, Math.Max(0, room.CameraViewingPoint(spot)));
            Log.LogInfo("Arrived in " + target.name + " at " + spot);
            if (goldToo)
            {
                goldToo = false;
                string from = RoomLog.TrophyRooms.Read(game.GetStorySession.saveState.deathPersistentSaveData.unrecognizedSaveStrings, game.world.name)[0];
                Trophy.Put(room, spot, 0, from, () => Log.LogInfo("Ate the one from " + from));
            }
            target = null;
        }

        // F8 starts every region in turn and logs where each gold piece would go.
        static List<string> tour;
        static int tourAt, tourRoom, tourWait;

        void Tour(RainWorldGame game)
        {
            if (game.manager.upcomingProcess != null) return;
            SaveState state = game.GetStorySession.saveState;
            if (tourAt < 0)
            {
                foreach (Region region in game.overWorld.regions)
                {
                    var dens = new List<string>();
                    foreach (string name in RainWorld.roomNameToIndex.Keys)
                        if (System.Text.RegularExpressions.Regex.IsMatch(name, "^" + region.name + "_S[0-9]+$")) dens.Add(name);
                    dens.Sort(StringComparer.Ordinal);
                    // Watcher regions only work as the Watcher.
                    if (dens.Count > 0 && (region.name.Length < 4 || region.name[0] != 'W')) tour.Add(dens[0]);
                }
                if (Input.GetKey(KeyCode.LeftControl)) tour.RemoveRange(0, Math.Max(0, tour.IndexOf("LW_S01")));
                Log.LogInfo("Tour of " + string.Join(" ", tour.ToArray()));
            }
            else if (tourAt < tour.Count && tourRoom >= 0)
            {
                string region = tour[tourAt].Split('_')[0];
                tourWait++;
                List<string> hidden = RoomLog.TrophyRooms.Read(state.deathPersistentSaveData.unrecognizedSaveStrings, region);
                if (game.world.name != region || hidden.Count == 0)
                {
                    if (tourWait < 900) return;
                    Log.LogWarning("TOUR " + tour[tourAt] + " gave nothing, world " + game.world.name);
                }
                else if (tourRoom < hidden.Count)
                {
                    AbstractRoom next = game.world.GetAbstractRoom(hidden[tourRoom]);
                    if (next.realizedRoom == null) next.RealizeRoom(game.world, game);
                    Room room = next.realizedRoom;
                    if ((room == null || !room.ReadyForPlayer || !room.readyForAI) && tourWait < 900) return;
                    if (tourWait >= 900) Log.LogWarning("TOUR " + next.name + " never loaded");
                    else
                    {
                        Vector2 spot = Trophy.FindSpot(room, TrophyMath.Seed(state.seed, next.name));
                        Log.LogInfo("TOUR " + next.name + (next.shelter ? " SHELTER " : " ") + Trophy.Kind + " at " + room.GetTilePosition(spot).x + "," + room.GetTilePosition(spot).y);
                    }
                    tourRoom++; tourWait = 0;
                    return;
                }
            }
            if (++tourAt >= tour.Count) { Log.LogInfo("TOUR finished"); tour = null; return; }
            tourRoom = 0; tourWait = 0;
            Log.LogInfo("TOUR start " + tour[tourAt]);
            game.manager.RequestMainProcessSwitch(ProcessManager.ProcessID.Game);
        }

        void TakeOver()
        {
            BepInEx.PluginInfo old;
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(ID, out old) && old.Instance != null)
                MonoMod.RuntimeDetour.HookGen.HookEndpointManager.RemoveAllOwnedBy(old.Instance.GetType().Assembly);
            try { MachineConnector.SetRegisteredOI(ID, Settings.Get()); ready = true; }
            catch (Exception e) { Log.LogError(e); }

            var world = FindObjectOfType<RainWorld>();
            var game = world == null || world.processManager == null ? null : world.processManager.currentMainLoop as RainWorldGame;
            if (game == null) { Log.LogInfo("Reloaded in the menu"); return; }
            foreach (AbstractRoom abstractRoom in game.world.abstractRooms)
            {
                if (abstractRoom.realizedRoom == null) continue;
                foreach (UpdatableAndDeletable thing in abstractRoom.realizedRoom.updateList.ToArray())
                {
                    if (thing.GetType().FullName != "RoomCounter.Trophy") continue;
                    var carried = thing as PhysicalObject;
                    if (carried != null) { carried.AllGraspsLetGoOfThisObject(true); carried.abstractPhysicalObject.Destroy(); }
                    thing.Destroy();
                }
            }
            foreach (RoomCamera cam in game.cameras)
            {
                if (cam.hud == null) continue;
                foreach (HUD.HudPart part in cam.hud.parts)
                    if (part.GetType().FullName == "RoomCounter.CounterPart") part.slatedForDeletion = true;
                cam.hud.AddPart(new CounterPart(cam.hud));
            }
            Log.LogInfo("Reloaded during a game");
        }
#endif

        static bool Holds(Player player)
        {
            // The game eats from the first hand with something edible in it.
            foreach (Creature.Grasp grasp in player.grasps)
                if (grasp != null && grasp.grabbed is IPlayerEdible) return grasp.grabbed is Trophy;
            return false;
        }
    }

    public class CounterPart : HUD.HudPart
    {
        readonly FLabel title, count, percent, trophyCount;
        FSprite trophyIcon;
        AbstractRoom lastRoom;
        World countedWorld;
        int visited, total, trophiesFound, trophiesTotal;
        bool trophyPlaced;
        bool lastGuess, broken;
        float fade, lastFade;

        public CounterPart(HUD.HUD hud) : base(hud)
        {
            title = Make(new Color(0.66f, 0.64f, 0.70f));
            count = Make(new Color(1f, 1f, 1f));
            percent = Make(new Color(0.66f, 0.64f, 0.70f));
            trophyCount = Make(new Color(1f, 1f, 1f));
        }

        // The game's own large menu lettering.
        FLabel Make(Color color)
        {
            var label = new FLabel(RWCustom.Custom.GetDisplayFont(), "")
            {
                alignment = FLabelAlignment.Right, alpha = 0f, color = color
            };
            hud.fContainers[1].AddChild(label);
            return label;
        }

        public override void Update()
        {
            base.Update();
            lastFade = fade;
            if (broken) return;
            try { Step(); }
            catch (Exception e)
            {
                // Never let the counter break the game: log once and switch off.
                broken = true; fade = 0f;
                Plugin.Log.LogError(e);
            }
        }

        void Step()
        {
            var player = hud.owner as Player;
            Room room = player == null ? null : player.room;   // null while in a pipe
            if (room != null && room.game.IsStorySession)
            {
                AbstractRoom here = room.abstractRoom;
                bool guess = Settings.UseOldProgress.Value;
                if (here != lastRoom || room.world != countedWorld || guess != lastGuess)
                {
                    lastRoom = here; countedWorld = room.world; lastGuess = guess;
                    trophyPlaced = false;
                    Count(room.world, here, guess);
                }
                if (!trophyPlaced && Settings.HideTrophies.Value && room.readyForAI)
                {
                    trophyPlaced = true;
                    PlaceTrophy(room);
                }
            }
            bool show = total > 0 && (Settings.AlwaysShow.Value || (hud.map != null && hud.map.visible));
            fade = Mathf.Clamp01(fade + (show ? 0.1f : -0.1f));
            if (show)
            {
                bool rooms = Settings.ShowRooms.Value, part = Settings.ShowPercentage.Value, left = Settings.RoomsLeft.Value;
                title.text = !rooms && !part ? "" : rooms && left ? "Rooms left" : "Rooms";
                count.text = rooms ? RoomMath.CountText(left, visited, total) : "";
                percent.text = part ? RoomMath.PercentText(visited, total) : "";
                bool trophies = Settings.ShowGoldnuts.Value && Settings.HideTrophies.Value && trophiesTotal > 0;
                if (trophies && trophyIcon == null)
                {
                    trophyIcon = new FSprite(Trophy.Picture(0), true) { alpha = 0f };
                    trophyIcon.scale = 19.6f / trophyIcon.height;
                    hud.fContainers[1].AddChild(trophyIcon);
                }
                if (trophyIcon != null) trophyIcon.isVisible = trophies;
                trophyCount.text = trophies ? trophiesFound + " / " + trophiesTotal : "";
            }
        }

        // Some regions have gate rooms that are not marked as gates.
        static bool IsGate(AbstractRoom room)
        {
            return room.gate || room.name.StartsWith("GATE_", StringComparison.Ordinal);
        }

        static int Far(Dictionary<string, int> far, string name)
        {
            int steps;
            return far.TryGetValue(name, out steps) ? steps : 0;
        }

        static List<string> Save(World world)
        {
            return world.game.GetStorySession.saveState.deathPersistentSaveData.unrecognizedSaveStrings;
        }

        void PlaceTrophy(Room room)
        {
            string region = room.world.name, name = room.abstractRoom.name;
            List<string> save = Save(room.world);
            if (!RoomLog.TrophyRooms.Read(save, region).Contains(name) || RoomLog.TrophiesFound.Read(save, region).Contains(name)) return;
            if (Trophy.Exists(room.game, name)) return;
            int seed = TrophyMath.Seed(room.game.GetStorySession.saveState.seed, name);
            Trophy.Put(room, Trophy.FindSpot(room, seed), TrophyMath.Draw(seed), name, () =>
            {
                int before = RoomLog.TrophiesFound.Read(save, region).Count;
                RoomLog.TrophiesFound.Add(save, region, name);
                lastRoom = null;   // count again
                Announce(before, RoomLog.TrophiesFound.Read(save, region).Count, RoomLog.TrophyRooms.Read(save, region).Count);
            });
            Plugin.Log.LogInfo("Gold placed in " + name);
#if DEV
            Plugin.Log.LogInfo("Stands on: " + Trophy.Kind);
#endif
        }

        void Count(World world, AbstractRoom here, bool guess)
        {
            total = 0; visited = 0;
            if (world.singleRoomWorld || world.name == null) return;
            trophiesTotal = 0; trophiesFound = 0;
            List<string> save = Save(world);
            if (!here.offScreenDen && !IsGate(here)) RoomLog.Visited.Add(save, world.name, here.name);
            var been = new HashSet<string>(RoomLog.Visited.Read(save, world.name));
            if (guess && world.regionState != null) been.UnionWith(world.regionState.roomsVisited);

            AbstractRoom[] rooms = world.abstractRooms;
            var links = new int[rooms.Length][];
            var usable = new bool[rooms.Length];
            var starts = new List<int>();
            for (int i = 0; i < rooms.Length; i++)
            {
                AbstractRoom r = rooms[i];
                usable[i] = !r.offScreenDen;
                links[i] = new int[r.connections.Length];
                for (int c = 0; c < r.connections.Length; c++)
                    links[i][c] = r.connections[c] < 0 ? -1 : r.connections[c] - world.firstRoomIndex;
                if (r == here) starts.Add(i);
            }
            HashSet<int> reachable = RoomMath.Reachable(links, usable, starts);
            var deadEnds = new List<string>();
            var others = new List<string>();
            foreach (int i in reachable)
            {
                if (IsGate(rooms[i])) continue;   // gates belong to two regions, so count neither
                total++;
                if (been.Contains(rooms[i].name)) visited++;
                if (rooms[i].shelter) continue;   // too easy a hiding place
                var ways = new HashSet<int>(links[i]);
                ways.IntersectWith(reachable);
                bool behindShelter = true;   // rooms you only reach through a shelter are part of it
                foreach (int way in ways) if (!rooms[way].shelter) behindShelter = false;
                if (behindShelter) continue;
                (ways.Count == 1 ? deadEnds : others).Add(rooms[i].name);
            }

            if (!Settings.HideTrophies.Value) return;
            // Too few dead ends: fill up from the third of the other rooms farthest from any gate.
            var gates = new List<int>();
            foreach (int i in reachable) if (IsGate(rooms[i])) gates.Add(i);
            Dictionary<string, int> far = RoomMath.Distances(links, usable, gates, i => rooms[i].name);
            others.Sort((a, b) => Far(far, b) != Far(far, a) ? Far(far, b).CompareTo(Far(far, a)) : string.CompareOrdinal(a, b));
            others = others.GetRange(0, Math.Min(others.Count, Math.Max(12, others.Count / 3)));
            List<string> hidden = RoomLog.TrophyRooms.Read(save, world.name);
            if (hidden.Count == 0)
            {
                int seed = TrophyMath.Seed(world.game.GetStorySession.saveState.seed, world.name);
                hidden = TrophyMath.Pick(deadEnds, others, seed, TrophyMath.HowMany(deadEnds.Count));
                foreach (string name in hidden) RoomLog.TrophyRooms.Add(save, world.name, name);
            }
            trophiesTotal = hidden.Count;
            trophiesFound = RoomLog.TrophiesFound.Read(save, world.name).Count;
            Plugin.Log.LogInfo(world.name + " " + here.name + ": rooms " + visited + "/" + total + ", gold " + trophiesFound + "/" + trophiesTotal + " in " + string.Join(" ", hidden.ToArray()));
        }

        // The game's own bar at the bottom of the screen, with our goldnut and count on it.
        class Notice { public HUD.TextPrompt.Message Bar; public string Before, After; }
        readonly List<Notice> notices = new List<Notice>();
        const int NoticeTime = 220, NoticeStep = 70;   // ticks it stays, and ticks until the number goes up
        FLabel noticeCount;
        FSprite noticeIcon;

        void Announce(int before, int after, int all)
        {
            HUD.TextPrompt prompt = hud.textPrompt;
            if (prompt == null) return;
            prompt.AddMessage(" ", 10, NoticeTime, true, true, 0f, new List<MultiplayerUnlocks.SandboxUnlockID>());
            notices.Add(new Notice { Bar = prompt.messages[prompt.messages.Count - 1], Before = before + " / " + all, After = after + " / " + all });
        }

        void DrawNotice(float timeStacker)
        {
            if (notices.Count == 0) return;
            HUD.TextPrompt prompt = hud.textPrompt;
            notices.RemoveAll(n => !prompt.messages.Contains(n.Bar));
            if (noticeCount == null)
            {
                // Made only now, so that they lie on top of the bar.
                noticeCount = Make(new Color(1f, 1f, 1f));
                noticeCount.alignment = FLabelAlignment.Left;
                noticeIcon = new FSprite(Trophy.Picture(0), true);
                noticeIcon.scale = 28f / noticeIcon.height;
                hud.fContainers[1].AddChild(noticeIcon);
            }
            Notice now = prompt.messages.Count == 0 ? null : notices.Find(n => n.Bar == prompt.messages[0]);
            float alpha = 0f;
            if (now != null && prompt.currentlyShowing == HUD.TextPrompt.InfoID.Message)
            {
                float show = Mathf.Lerp(prompt.lastShow, prompt.show, timeStacker);
                alpha = RWCustom.Custom.SCurve(Mathf.InverseLerp(0.5f, 1f, show), 0.8f);
                noticeCount.text = now.Bar.time > NoticeTime - NoticeStep ? now.Before : now.After;
            }
            Vector2 safe = hud.rainWorld.options.SafeScreenOffset;
            noticeIcon.x = safe.x + 20.01f + noticeIcon.width / 2f;
            noticeCount.x = safe.x + 32.01f + noticeIcon.width;
            noticeIcon.y = noticeCount.y = safe.y + 30.01f;
            noticeIcon.alpha = noticeCount.alpha = alpha;
        }

        public override void Draw(float timeStacker)
        {
            DrawNotice(timeStacker);
            Vector2 screen = hud.rainWorld.options.ScreenSize;
            float alpha = Mathf.Lerp(lastFade, fade, timeStacker);
            Row(screen.x - 30.01f, screen.y - 35.01f, alpha, percent, count, title);
            float second = screen.y - (title.text.Length > 0 ? 72.01f : 35.01f);   // moves up when it is alone
            float left = Row(screen.x - 30.01f, second, alpha, trophyCount);
            if (trophyIcon == null) return;
            trophyIcon.alpha = alpha;
            trophyIcon.x = left + 10f - trophyIcon.width / 2f;
            trophyIcon.y = second;
        }

        // Laid out from the right edge. Returns where the next thing to the left would end.
        static float Row(float right, float y, float alpha, params FLabel[] labels)
        {
            foreach (FLabel label in labels)
            {
                label.alpha = alpha;
                if (label.text.Length == 0) continue;
                label.x = right;
                label.y = y;
                right -= label.textRect.width + 22f;
            }
            return right;
        }

        public override void ClearSprites()
        {
            base.ClearSprites();
            title.RemoveFromContainer();
            count.RemoveFromContainer();
            percent.RemoveFromContainer();
            if (trophyIcon != null) trophyIcon.RemoveFromContainer();
            trophyCount.RemoveFromContainer();
            if (noticeCount != null) { noticeCount.RemoveFromContainer(); noticeIcon.RemoveFromContainer(); }
        }
    }
}
