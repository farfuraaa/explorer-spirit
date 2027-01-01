using System;
using System.Collections.Generic;
using System.IO;
using RWCustom;
using UnityEngine;

namespace RoomCounter
{
    // A rock you can eat: it is thrown, bounces, rolls and stuns like one.
    // Hold grab to eat it. It only counts once the last bite is gone.
    public class Trophy : Rock, IPlayerEdible
    {
        const float Size = 19f, Radius = 6f;   // a rock has a radius of 5
        const int WholeBites = 3;
        const string Glint = "illustrations/roomglint";
        static readonly Color Gold = new Color(1f, 0.78f, 0.28f);
        public static readonly List<Trophy> Live = new List<Trophy>();
        static AbstractPhysicalObject.AbstractObjectType kind;

        readonly Vector2 rest;
        readonly int picture;
        readonly string origin;
        readonly Action eaten;
        LightSource glow, halo;
        bool touched, tall;
        int bites = WholeBites, tick, holdTime;
        float time, lastTime;

        public int BitesLeft { get { return bites; } }
        public int FoodPoints { get { return 0; } }
        public bool Edible { get { return true; } }
        public bool AutomaticPickUp { get { return true; } }

        Trophy(AbstractPhysicalObject thing, Vector2 home, int picture, string origin, Action eaten) : base(thing, thing.world)
        {
            rest = home; this.picture = picture; this.origin = origin; this.eaten = eaten;
            bodyChunks[0].rad = Radius;
            firstChunk.HardSetPosition(home);
            tick = picture % TrophyMath.TwinkleEvery;   // so they do not all flash together
        }

        public static void Put(Room room, Vector2 home, int picture, string origin, Action eaten)
        {
            if (kind == null) kind = new AbstractPhysicalObject.AbstractObjectType("ExplorerGold", true);
            home = Ground(room, home);
            // Never saved by the game: when its room unloads it goes, and it is put back next visit.
            var thing = new AbstractPhysicalObject(room.world, kind, null, room.GetWorldCoordinate(home), room.game.GetNewID());
            thing.destroyOnAbstraction = true;
            var trophy = new Trophy(thing, home, picture, origin, eaten);
            thing.realizedObject = trophy;
            room.abstractRoom.AddEntity(thing);
            trophy.PlaceInRoom(room);
            trophy.firstChunk.HardSetPosition(home);
            Live.Add(trophy);
        }

        // From the middle of a tile straight down to where a goldnut touches the ground.
        static Vector2 Ground(Room room, Vector2 middle)
        {
            IntVector2 tile = room.GetTilePosition(middle);
            int drop = Drop(room, tile.x, tile.y, 3);
            if (drop < 0) return middle;   // high on a pole
            Vector2 here = room.MiddleOfTile(tile.x, tile.y - drop);
            return here + new Vector2(0f, room.GetTile(tile.x, tile.y - drop).Terrain == Room.Tile.TerrainType.Slope ? Radius * 1.4f : Radius - 10f);
        }

        // How many tiles down the ground is, or -1 when it is further than "most".
        static int Drop(Room room, int x, int y, int most)
        {
            for (int down = 0; down <= most && y - down > 0; down++)
            {
                Room.Tile below = room.GetTile(x, y - down - 1);
                if (room.GetTile(x, y - down).Terrain == Room.Tile.TerrainType.Slope || below.Solid || below.Terrain == Room.Tile.TerrainType.Floor) return down;
            }
            return -1;
        }

        // Still somewhere in this game, perhaps carried off to another room.
        public static bool Exists(RainWorldGame game, string origin)
        {
            Live.RemoveAll(t => t.slatedForDeletetion || t.abstractPhysicalObject.slatedForDeletion
                || t.abstractPhysicalObject.realizedObject != t || t.abstractPhysicalObject.world.game != game);
            return Live.Exists(t => t.origin == origin);
        }

        void Vanish()
        {
            AllGraspsLetGoOfThisObject(true);
            Destroy();
            abstractPhysicalObject.Destroy();
        }

        public void BitByPlayer(Creature.Grasp grasp, bool eu)
        {
            bites--;
            room.PlaySound(bites == 0 ? SoundID.Slugcat_Eat_Dangle_Fruit : SoundID.Slugcat_Bite_Dangle_Fruit, firstChunk);
            firstChunk.MoveFromOutsideMyUpdate(eu, grasp.grabber.mainBodyChunk.pos);
            if (bites > 0) return;
            room.PlaySound(SoundID.Token_Collect, firstChunk.pos);
            ((Player)grasp.grabber).ObjectEaten(this);
            eaten();
            Vanish();
        }

        public void ThrowByPlayer() { }

#if DEV
        public static string Kind;

        public override void ChangeMode(Mode newMode)
        {
            if (newMode != mode) Plugin.Log.LogInfo("Goldnut from " + origin + ": " + newMode + " at " + firstChunk.pos + ", speed " + firstChunk.vel.magnitude);
            base.ChangeMode(newMode);
        }

        public override bool HitSomething(SharedPhysics.CollisionResult result, bool eu)
        {
            if (result.obj != null) Plugin.Log.LogInfo("Goldnut hit " + result.obj);
            return base.HitSomething(result, eu);
        }
#endif

        // Every tile open to one of the room's exits, walking, climbing or swimming.
        static bool[,] Reach(Room room)
        {
            var seen = new bool[room.TileWidth, room.TileHeight];
            var todo = new Queue<IntVector2>();
            foreach (ShortcutData way in room.shortcuts)
                if (way.shortCutType == ShortcutData.Type.RoomExit) todo.Enqueue(way.StartTile);
            bool first = true;
            for (int left = todo.Count; todo.Count > 0; left--)
            {
                if (left <= 0) first = false;
                IntVector2 at = todo.Dequeue();
                if (at.x < 0 || at.y < 0 || at.x >= room.TileWidth || at.y >= room.TileHeight || seen[at.x, at.y]) continue;
                if (!first && room.GetTile(at).Solid) continue;
                seen[at.x, at.y] = true;
                foreach (IntVector2 step in RWCustom.Custom.fourDirections) todo.Enqueue(at + step);
            }
            return seen;
        }

        // Somewhere a climbing creature can stand and still get out of the room again.
        public static Vector2 FindSpot(Room room, int seed)
        {
            CreatureTemplate walker = StaticWorld.GetCreatureTemplate(CreatureTemplate.Type.Scavenger);
            var good = new List<IntVector2>();
            var platform = new List<IntVector2>();
            var low = new List<IntVector2>();
            var climb = new List<IntVector2>();
            var any = new List<IntVector2>();
            var wet = new List<IntVector2>();
            var open = new List<IntVector2>();
            bool[,] reach = Reach(room);
            for (int x = 1; x < room.TileWidth - 1; x++)
                for (int y = 1; y < room.TileHeight - 1; y++)
                {
                    Room.Tile tile = room.GetTile(x, y);
                    if (tile.Solid || tile.Terrain == Room.Tile.TerrainType.ShortcutEntrance) continue;
                    if (reach[x, y]) (tile.AnyWater ? wet : open).Add(new IntVector2(x, y));
                    if (tile.AnyWater) continue;
                    AItile.Accessibility kind = room.aimap.getAItile(x, y).acc;
                    bool floor = kind == AItile.Accessibility.Floor;
                    if (!floor && kind != AItile.Accessibility.Climb) continue;
                    // Needs something to stand on: the game also calls some tiles high on a wall "floor".
                    Room.Tile below = room.GetTile(x, y - 1);
                    if (floor && !below.Solid && below.Terrain != Room.Tile.TerrainType.Floor) continue;
                    var spot = new IntVector2(x, y);
                    if (!room.aimap.AnyExitReachableFromTile(spot, walker)) { if (floor && reach[x, y]) any.Add(spot); }
                    else if (floor) (below.Solid ? good : platform).Add(spot);
                    else (Drop(room, x, y, 3) < 0 ? climb : low).Add(spot);   // a pole, if possible just above the ground
                }
            List<IntVector2> from = good.Count > 0 ? good : platform.Count > 0 ? platform : low.Count > 0 ? low : climb.Count > 0 ? climb : any.Count > 0 ? any
                : wet.Count > 0 ? wet : open;   // flooded rooms, and rooms with nothing to stand on
#if DEV
            Kind = (from == good ? "floor" : from == platform ? "platform" : from == low ? "low pole" : from == climb ? "climb" : from == any ? "floor?" : from == wet ? "WATER" : "OPEN") + " " + from.Count;
#endif
            if (from.Count == 0) return room.MiddleOfTile(room.LocalCoordinateOfNode(0));
            return room.MiddleOfTile(from[new System.Random(seed).Next(from.Count)]);
        }

        public override void Update(bool eu)
        {
            base.Update(eu);
            if (room == null) return;
            lastTime = time;
            time += 0.05f;
            tick++;
            if (grabbedBy.Count > 0 && !touched)
            {
                touched = true;
                foreach (RoomCamera cam in room.game.cameras)
                    foreach (RoomCamera.SpriteLeaser leaser in cam.spriteLeasers)
                        if (leaser.drawableObject == this) AddToContainer(leaser, cam, null);
            }
            if (!touched)
            {
                // Lies still where it was hidden until somebody takes it.
                firstChunk.HardSetPosition(rest);
                firstChunk.vel = Vector2.zero;
                rotation = lastRotation = tall ? Vector2.right : Vector2.up;   // on its flat side
                rotationSpeed = 0f;
            }
            // Would otherwise be written into the save with the shelter.
            if (room.abstractRoom.shelter && room.shelterDoor != null && room.shelterDoor.IsClosing) { Vanish(); return; }

            // Spearmaster has no mouth, so the game never lets them bite. Holding grab works here anyway.
            Player holder = grabbedBy.Count > 0 ? grabbedBy[0].grabber as Player : null;
            bool spear = holder != null && ModManager.MSC && holder.SlugCatClass == MoreSlugcats.MoreSlugcatsEnums.SlugcatStatsName.Spear;
            holdTime = spear && holder.input[0].pckp ? holdTime + 1 : 0;
            if (holdTime >= 30) { holdTime = 0; BitByPlayer(grabbedBy[0], eu); if (bites < 1) return; }

            float pulse = 0.5f + 0.5f * (float)Math.Sin(time * 1.3f);
            glow = Light(glow, false, 150f + 30f * pulse, 0.85f);
            halo = Light(halo, true, 34f + 8f * pulse, 0.3f + 0.15f * pulse);
        }

        LightSource Light(LightSource light, bool flat, float rad, float alpha)
        {
            if (light == null || light.slatedForDeletetion || light.room != room)
            {
                light = new LightSource(firstChunk.pos, false, Gold, this);
                light.affectedByPaletteDarkness = flat ? 0f : 0.5f;
                light.requireUpKeep = true;
                light.flat = flat;
                room.AddObject(light);
            }
            light.stayAlive = true;
            light.setPos = firstChunk.pos;
            light.setRad = rad;
            light.setAlpha = alpha;
            return light;
        }

        // Nadav's drawings: illustrations/roomtrophy_1.png, _2, _3 and so on.
        // Add another numbered picture and it joins the draw.
        public static string Picture(int pick)
        {
            int count = 0;
            while (File.Exists(AssetManager.ResolveFilePath("illustrations/roomtrophy_" + (count + 1) + ".png"))) count++;
            if (count == 0) return "Circle20";
            string name = "illustrations/roomtrophy_" + (1 + pick % count);
            if (!Futile.atlasManager.DoesContainElementWithName(name)) Futile.atlasManager.LoadImage(name);
            return Futile.atlasManager.DoesContainElementWithName(name) ? name : "Circle20";
        }

        public override void InitiateSprites(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam)
        {
            var sprite = new FSprite(Picture(picture), true);
            tall = sprite.height > sprite.width;
            sprite.scale = Size / Math.Max(sprite.width, sprite.height);
            bool loaded = Futile.atlasManager.DoesContainElementWithName(Glint);
            if (!loaded && File.Exists(AssetManager.ResolveFilePath(Glint + ".png")))
            {
                Futile.atlasManager.LoadImage(Glint);
                loaded = Futile.atlasManager.DoesContainElementWithName(Glint);
            }
            var glint = new FSprite(loaded ? Glint : "Circle20", true) { alpha = 0f };
            var trail = new TriangleMesh("Futile_White", new[] { new TriangleMesh.Triangle(0, 1, 2) }, false) { color = Gold };
            sLeaser.sprites = new[] { sprite, glint, trail };
            AddToContainer(sLeaser, rCam, null);
        }

        public override void DrawSprites(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
        {
            Vector2 pos = Vector2.Lerp(firstChunk.lastPos, firstChunk.pos, timeStacker);
            sLeaser.sprites[0].x = pos.x - camPos.x;
            sLeaser.sprites[0].y = pos.y - camPos.y;
            Vector2 up = Vector3.Slerp(lastRotation, rotation, timeStacker);
            sLeaser.sprites[0].rotation = Custom.AimFromOneVectorToAnother(Vector2.zero, up);
            // The same streak a thrown rock leaves.
            var trail = (TriangleMesh)sLeaser.sprites[2];
            trail.isVisible = mode == Mode.Thrown;
            if (trail.isVisible)
            {
                Vector2 tail = Vector2.Lerp(tailPos, firstChunk.lastPos, timeStacker);
                Vector2 along = (pos - tail).normalized, side = new Vector2(-along.y, along.x) * 3f;
                trail.MoveVertice(0, pos + side - camPos);
                trail.MoveVertice(1, pos - side - camPos);
                trail.MoveVertice(2, tail - camPos);
            }
            // Smaller with every bite, and white for a moment when it is in reach.
            sLeaser.sprites[0].scale = Size / Math.Max(sLeaser.sprites[0].element.sourceSize.x, sLeaser.sprites[0].element.sourceSize.y)
                * (0.5f + 0.5f * bites / WholeBites);
            sLeaser.sprites[0].alpha = blink > 0 && tick % 4 < 2 ? 0.4f : 1f;
            // Each flash appears on a different part of the nugget.
            float shine = TrophyMath.Twinkle(tick + timeStacker);
            var spot = new System.Random(picture + tick / TrophyMath.TwinkleEvery);
            FSprite glint = sLeaser.sprites[1];
            glint.x = sLeaser.sprites[0].x - 4f + 7f * (float)spot.NextDouble();
            glint.y = sLeaser.sprites[0].y - 1f + 4f * (float)spot.NextDouble();
            glint.alpha = shine;
            glint.scale = (5f + 13f * shine) / 64f;
            glint.rotation = 25f * shine;
            if (slatedForDeletetion || room != rCam.room) sLeaser.CleanSpritesAndRemove();
        }

        public override void ApplyPalette(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, RoomPalette palette) { }

        public override void AddToContainer(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, FContainer newContainer)
        {
            sLeaser.sprites[0].RemoveFromContainer();
            sLeaser.sprites[2].RemoveFromContainer();
            // In front of plants and pipes until somebody takes it, so nothing can hide it.
            FContainer place = !touched ? rCam.ReturnFContainer("Bloom") : newContainer ?? rCam.ReturnFContainer("Items");
            place.AddChild(sLeaser.sprites[2]);
            place.AddChild(sLeaser.sprites[0]);
            // Drawn in front of the room's darkness, so the flash shows in dark rooms too.
            sLeaser.sprites[1].RemoveFromContainer();
            rCam.ReturnFContainer("Bloom").AddChild(sLeaser.sprites[1]);
        }
    }
}
