using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;
using Runner_Game.StateManagement;

namespace Runner_Game.Screens
{
    /// <summary>
    /// Dress up the miner, the player with his gear slots next to him (two small augment spots) and a bag of everything else you own
    /// Mouse drags items in and out, keys / controller pick one up with Enter and put it down with Enter
    /// </summary>
    public class GearScreen : GameScreen
    {
        private Texture2D _pixel;
        private Texture2D _background;  // dark cave gear room, it's a full screen now not a popup
        private Texture2D _card, _portrait, _heart, _petSheet;  // shop's crystal card for the slots and bag spots
        private readonly FlyingPet _flyer = new();  // Mini Bat / Dragon Head in the pet nook
        private Texture2D _button;
        private SpriteFont _backFont;
        private Song _music;
        private Texture2D _glow;  // torch glow  // Minor Motif
        private Gem3D _gem3D;  // the info box's level gems, the shop's spinning ones
        private readonly System.Collections.Generic.List<(Vector2 At, float Size, Color Tint, float Alpha)> _levelGems = new();  // 3D so drawn between batches
        private Texture2D _player;
        private Texture2D[] _icons;

        // The spots down the column in order, the two augment spots sit side by side
        private static readonly Slot[] Spots = { Slot.Weapon, Slot.Ability, Slot.Armor, Slot.Armor2, Slot.Skin, Slot.Pet };
        private static string SlotName(Slot s) => s switch { Slot.Weapon => "Weapon", Slot.Ability => "Ability", Slot.Skin => "Skin", Slot.Pet => "Pet", _ => "Augment" };
        private static bool Fits(ItemId id, int spot) => Shop.Get(id).Slot == Spots[spot] || Shop.Get(id).Slot == Slot.Armor && Spots[spot] == Slot.Armor2;
        private static int SpotWith(ItemId id) => Array.FindIndex(Spots, s => Shop.Equipped(s) == id);  // -1 = in the bag
        private static int SpotFor(ItemId id) => Shop.Get(id).Slot != Slot.Armor ? Array.IndexOf(Spots, Shop.Get(id).Slot) : Shop.Equipped(Slot.Armor) != null && Shop.Equipped(Slot.Armor2) == null ? 3 : 2;
        private static readonly Color PlayerTint = new Color(185, 205, 255);  // same blue as in the cave

        // Layout like an RPG inventory: miner in his cave nook with HP under him, the 4 gear slots in a column, the bag grid on the right, details under it
        private const int Cell = 64;
        private const int BagColumns = 6;
        private const int BagRows = 3;  // 18 showing, scrolls for more
        private static readonly Rectangle Panel = new Rectangle(36, 34, 782, 418);  // roomy enough that nothing touches the crystal frame
        private static readonly Rectangle Portrait = new Rectangle(86, 78, 172, 131);
        private static readonly Rectangle PetBox = new Rectangle(Portrait.Center.X - 62, 252, 124, 94);  // smaller nook under the HP for your pet
        private static readonly Rectangle BagArea = new Rectangle(380, 104, BagColumns * Cell, BagRows * Cell);

        // Filter tabs over the bag (click, Q / E, or LB / RB)
        private static readonly (string Name, Slot? Slot)[] Filters = { ("All", null), ("Weapons", Slot.Weapon), ("Abilities", Slot.Ability), ("Augments", Slot.Armor), ("Skins", Slot.Skin), ("Pets", Slot.Pet) };
        private static readonly Slot[] SlotOrder = { Slot.Weapon, Slot.Ability, Slot.Armor, Slot.Skin, Slot.Pet };
        private static Rectangle FilterRect(int f) => new Rectangle(BagArea.X + f * Cell, 74, Cell - 4, 24);
        private int _filter;
        private float _pillX = -1;  // the pill under the open filter tab, slides over when it flips
        private static readonly Rectangle InfoBox = new Rectangle(380, 316, 388, 100);
        private static readonly Rectangle BackButton = new Rectangle(97, 360, 150, 40);
        private static Rectangle SlotRectangle(int spot) => spot is 2 or 3 ? new Rectangle(271 + (spot - 2) * 42, 221, 38, 38)  // augments: two smaller ones side by side
            : new Rectangle(287, 74 + (spot < 2 ? spot : spot - 1) * 70, 52, 52);  // stacked, name under each (weapon, ability, augments, skin, pet)
        private Rectangle BagRectangle(int i) => new Rectangle(BagArea.X + i % BagColumns * Cell, BagArea.Y + (i / BagColumns - _bagScroll) * Cell, Cell - 4, Cell - 4);
        private bool BagShowing(int i) => i / BagColumns >= _bagScroll && i / BagColumns < _bagScroll + BagRows;
        private int _bagScroll;  // first bag row showing, the bag scrolls once there's more than fits

        // Keyboard / controller focus, area 0 = slots, 1 = bag, 2 = back button, 3 = filter tabs
        private int _area;
        private int _index;
        private ItemId? _held;          // picked up with Enter (keys / controller)
        private ItemId? _dragging;      // being dragged with the mouse
        private Vector2 _dragStart;
        private bool _dragMoved;
        private ItemId? _hover;         // under the mouse, gets the little overview popup
        private ItemId? _selected;      // last thing clicked or focused, the info box talks about it
        private string _message = "";
        private float _messageTime;
        private MouseState _lastMouse;

        public GearScreen()
        {
            TransitionOnTime = TimeSpan.FromSeconds(0.2);
            TransitionOffTime = TimeSpan.FromSeconds(0.2);
        }

        // Everything you own that isn't on you right now (hidden items stay out)
        // sorted by type, then best rarity first, then name, only the picked tab's type
        private Item[] Bag() => Shop.Items.Where(i => Shop.Owns(i.Id) && i.InShop && !Shop.IsEquipped(i.Id) && i.Id != ItemId.SkinExplorer && i.Slot != Slot.Health  // default skin is just an empty skin slot
                && (Filters[_filter].Slot is not Slot f || i.Slot == f))
            .OrderBy(i => Array.IndexOf(SlotOrder, i.Slot)).ThenByDescending(i => Rarity.Tier(i.Id)).ThenBy(i => i.Name).ToArray();

        private void SetFilter(int f)
        {
            if (f == _filter) return;
            _filter = f; _bagScroll = 0;
            if (_area == 1) _index = 0;
            if (_area == 3) _index = f;  // the tab focus follows Q / E
            Sfx.UiMove();
        }

        public override void Activate()
        {
            var content = ScreenManager.Game.Content;
            _pixel = new Texture2D(ScreenManager.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _button = content.Load<Texture2D>("Images/Menu/title_button");
            _backFont = content.Load<SpriteFont>("Fonts/SettingsFont");
            _background = content.Load<Texture2D>("Images/Menu/gear_bg");
            _music = content.Load<Song>("Audio/Music/minor_motif");
            _glow = content.Load<Texture2D>("Images/Particles/particle");
            _gem3D = new Gem3D(ScreenManager.GraphicsDevice);
            _card = content.Load<Texture2D>("Images/Shop/item_card");
            _portrait = content.Load<Texture2D>("Images/Menu/gear_portrait");
            _heart = content.Load<Texture2D>("Images/Menu/gear_heart");
            _petSheet = content.Load<Texture2D>("Images/Boss/golem");  // the normal grey golem
            _flyer.Load(content);  // bat and dragon skull, whichever you've got on
            _player = content.Load<Texture2D>("Images/Gameplay/player_run");
            _icons = Array.ConvertAll(Shop.Items, item => content.Load<Texture2D>(item.Icon));
            _lastMouse = VirtualMouse.GetState();
        }

        public override void Update(GameTime gameTime, bool otherScreenHasFocus, bool coveredByOtherScreen)
        {
            base.Update(gameTime, otherScreenHasFocus, coveredByOtherScreen);
            _messageTime -= (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (!IsExiting) Music.Play(_music, 3.5f);  // the screen underneath brings its own song back when we leave
        }

        // Puts an item into a spot (only its own kind), says why if it can't
        private bool PutIn(ItemId id, int spot)
        {
            var item = Shop.Get(id);
            if (!Fits(id, spot)) { Say($"{item.Name} goes in the {SlotName(item.Slot)} slot"); Sfx.UiBack(); return false; }
            Shop.Equip(id, Spots[spot]);
            Sfx.UiPick();
            Say($"Equipped {item.Name}");
            return true;
        }

        private void TakeOff(int spot)
        {
            if (spot < 0 || Shop.Equipped(Spots[spot]) is not ItemId id) return;
            Shop.Unequip(Spots[spot]);
            Sfx.UiBack();
            Say($"Put away {Shop.Get(id).Name}");
        }

        private void Say(string text) { _message = text; _messageTime = 2f; }

        public override void HandleInput(GameTime gameTime, InputState input)
        {
            if (input.IsNewKeyPress(Keys.Escape) || input.IsNewButtonPress(Buttons.Back))
            {
                Sfx.UiBack();
                if (_held != null) { _held = null; return; }  // first Esc just drops what you're holding
                ExitScreen();
                return;
            }
            int turn = input.IsNewKeyPress(Keys.Q) || input.IsNewButtonPress(Buttons.LeftShoulder) ? -1 : input.IsNewKeyPress(Keys.E) || input.IsNewButtonPress(Buttons.RightShoulder) ? 1 : 0;
            if (turn != 0) SetFilter((_filter + turn + Filters.Length) % Filters.Length);
            var was = (_area, _index);
            int wasFilter = _filter;
            HandleKeys(input);
            if (_area == 1 && (_area, _index) != was) _bagScroll = Math.Clamp(_bagScroll, _index / BagColumns - BagRows + 1, _index / BagColumns);  // keys past the edge scroll the bag
            HandleMouse();
            if ((_area, _index) != was && _filter == wasFilter && !IsExiting) Sfx.UiMove();  // a new filter already clicked
        }

        private void HandleKeys(InputState input)
        {
            var bag = Bag();
            int last = Math.Max(0, bag.Length - 1);
            int RowStart(int visibleRow) => Math.Min((_bagScroll + visibleRow) * BagColumns, last);  // first cell of a bag row on screen
            // Arrows go to whatever's next that way (the map in shots/gear_nav_mock.png): Back on the far left, the slot column,
            // then the filter tabs over the bag. Slots are 0 weapon, 1 ability, 2 / 3 augments side by side, 4 skin, 5 pet
            if (input.IsNewKeyPress(Keys.Up))
            {
                if (_area == 0) _index = _index switch { 1 => 0, 2 or 3 => 1, 4 => 2, 5 => 4, _ => _index };  // augments > ability, skin > augment 1
                else if (_area == 1) { if (_index >= BagColumns) _index -= BagColumns; else { _area = 3; _index %= BagColumns; SetFilter(_index); } }  // off the top: opens the tab above
            }
            if (input.IsNewKeyPress(Keys.Down))
            {
                if (_area == 0) _index = _index switch { 0 => 1, 1 => 2, 2 or 3 => 4, 4 => 5, _ => _index };
                else if (_area == 1) { int below = Math.Min(_index + BagColumns, last); if (below / BagColumns > _index / BagColumns) _index = below; }  // stops at the last row
                else if (_area == 3) { _area = 1; _index = Math.Min(_index, last); }
            }
            if (input.IsNewKeyPress(Keys.Right))
            {
                if (_area == 0) { if (_index == 2) _index = 3; else { _area = 1; _index = RowStart(_index switch { 0 => 0, 1 => 1, _ => 2 }); } }  // the bag row level with it
                else if (_area == 1) { if (_index % BagColumns < BagColumns - 1 && _index < last) _index++; }
                else if (_area == 2) { _area = 0; _index = 5; }
                else if (_area == 3 && _index < Filters.Length - 1) SetFilter(_index + 1);
            }
            if (input.IsNewKeyPress(Keys.Left))
            {
                if (_area == 0) { if (_index == 3) _index = 2; else _area = 2; }
                else if (_area == 1) { if (_index % BagColumns > 0) _index--; else { int row = Math.Clamp(_index / BagColumns - _bagScroll, 0, 2); _area = 0; _index = row switch { 0 => 0, 1 => 1, _ => 3 }; } }
                else if (_area == 3) { if (_index > 0) SetFilter(_index - 1); else { _area = 0; _index = 0; } }
            }
            if (_area == 1) _index = Math.Clamp(_index, 0, last);

            // What's under the cursor gets talked about in the info box
            ItemId? focused = _area == 0 ? Shop.Equipped(Spots[_index]) : _area == 1 && _index < bag.Length ? bag[_index].Id : null;
            if (focused != null && _held == null) _selected = focused;

            if (!input.IsNewKeyPress(Keys.Enter) || _area == 3) return;  // a tab's already open once you're on it
            if (_area == 2) { Sfx.UiBack(); ExitScreen(); return; }

            if (_held is ItemId held)
            {
                // Put it down, into a slot or back in the bag
                if (_area == 0) { if (PutIn(held, _index)) _held = null; }
                else { TakeOff(SpotWith(held)); _held = null; }
            }
            else if (focused is ItemId pick)
            {
                _held = pick;
                _selected = pick;
                Sfx.UiPick();
                // Jump straight to its slot from the bag so it's one more Enter to equip
                if (_area == 1) { _area = 0; _index = SpotFor(pick); }
                else { _area = 1; _index = 0; }
            }
        }

        private void HandleMouse()
        {
            var mouse = VirtualMouse.GetState();
            var position = mouse.Position;
            bool pressed = mouse.LeftButton == ButtonState.Pressed && _lastMouse.LeftButton == ButtonState.Released;
            bool released = mouse.LeftButton == ButtonState.Released && _lastMouse.LeftButton == ButtonState.Pressed;
            int wheel = mouse.ScrollWheelValue - _lastMouse.ScrollWheelValue;
            _lastMouse = mouse;

            // What's under the mouse
            var bag = Bag();
            int bagRows = (bag.Length + BagColumns - 1) / BagColumns;
            if (wheel != 0) _bagScroll -= Math.Sign(wheel);
            _bagScroll = Math.Clamp(_bagScroll, 0, Math.Max(0, bagRows - BagRows));  // also pulls it back when the bag shrinks
            _hover = null;
            int overSlot = -1;
            for (int s = 0; s < Spots.Length; s++) if (SlotRectangle(s).Contains(position)) { overSlot = s; _hover = Shop.Equipped(Spots[s]); }
            for (int i = 0; i < bag.Length; i++) if (BagShowing(i) && BagRectangle(i).Contains(position)) _hover = bag[i].Id;

            if (pressed)
            {
                if (BackButton.Contains(position)) { Sfx.UiBack(); ExitScreen(); return; }
                for (int f = 0; f < Filters.Length; f++) if (FilterRect(f).Contains(position)) { SetFilter(f); return; }
                if (_hover is ItemId grab)
                {
                    _dragging = grab;
                    _selected = grab;
                    _held = null;
                    _dragStart = position.ToVector2();
                    _dragMoved = false;
                }
            }
            if (_dragging != null && Vector2.Distance(position.ToVector2(), _dragStart) > 6) _dragMoved = true;

            if (released && _dragging is ItemId dropped)
            {
                bool fromSlot = Shop.IsEquipped(dropped);
                if (_dragMoved)
                {
                    if (overSlot >= 0) PutIn(dropped, overSlot);
                    else if (fromSlot && !SlotRectangle(SpotWith(dropped)).Contains(position)) TakeOff(SpotWith(dropped));  // dragged off = put away
                }
                else if (!fromSlot) PutIn(dropped, SpotFor(dropped));  // just a click on a bag item equips it
                _dragging = null;
            }
        }

        // Text scale that keeps it inside this many pixels (never bigger than the normal size)
        private float Fit(string text, float scale, float width) => MathF.Min(scale, width / MathF.Max(1, _backFont.MeasureString(text).X));

        public override void Draw(GameTime gameTime)
        {
            var spriteBatch = ScreenManager.SpriteBatch;
            var font = _backFont;
            float a = TransitionAlpha;
            var bag = Bag();

            spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            spriteBatch.Draw(_background, new Rectangle(0, 0, Game1.VirtualWidth, Game1.VirtualHeight), Color.White * a);
            // soft flickering glow on the two wall torches
            float time = (float)gameTime.TotalGameTime.TotalSeconds;
            foreach (var (torch, seed) in new[] { (new Vector2(58, 226), 0f), (new Vector2(767, 226), 2.3f) })
            {
                float flicker = 0.22f + 0.05f * MathF.Sin(time * 5 + seed) + 0.03f * MathF.Sin(time * 13 + seed * 2);
                spriteBatch.Draw(_glow, torch, null, new Color(255, 140, 50, 0) * flicker * a, 0f, new Vector2(8), 5.5f, SpriteEffects.None, 0f);
            }
            spriteBatch.Draw(_pixel, new Rectangle(Panel.X + 8, Panel.Y + 8, Panel.Width - 16, Panel.Height - 16), new Color(10, 20, 34) * 0.88f * a);  // navy like the shop, a touch see-through
            Hud.Frame(spriteBatch, Panel, 18, Color.White * a);  // crystal frame
            DrawText("Gear", new Vector2(427 - ScreenManager.TitleFont.MeasureString("Gear").X * 0.3f, 6), Color.Yellow, 0.6f, ScreenManager.TitleFont);

            // The miner running in place in his little cave nook
            spriteBatch.Draw(_portrait, Portrait, Color.White * a);
            _player = ScreenManager.Game.Content.Load<Texture2D>(Shop.SkinFolder(Shop.Equipped(Slot.Skin)) + "/run");  // shows the skin you have on (cached after the first load)
            int frame = (int)(gameTime.TotalGameTime.TotalSeconds * 8) % (_player.Width / 56);
            spriteBatch.Draw(_player, new Rectangle(Portrait.Center.X - 70, Portrait.Bottom - 12 - 92, 140, 92), new Rectangle(frame * 56, 0, 56, 37), PlayerTint * a);

            // Max health from the shop's health upgrade, same as the run
            float maxHealth = Shop.MaxHealth;
            float beat = (float)gameTime.TotalGameTime.TotalSeconds % 2.2f;  // two quick thumps then a rest
            static float Thump(float t, float at) => t >= at && t < at + 0.16f ? MathF.Sin(MathHelper.Pi * (t - at) / 0.16f) : 0f;
            float pump = 22 * (1 + 0.22f * Thump(beat, 0f) + 0.15f * Thump(beat, 0.24f));
            string hp = $"HP  {maxHealth * 100:0}";
            float hpLeft = Portrait.Center.X - (32 + ScreenManager.NumberFont.MeasureString(hp).X * 0.42f) / 2;  // heart + gap + text, centered under him
            spriteBatch.Draw(_heart, new Vector2(hpLeft + 11, Portrait.Bottom + 25), null, Color.White * a, 0f, new Vector2(_heart.Width / 2f, _heart.Height / 2f), pump / _heart.Width, SpriteEffects.None, 0f);
            DrawText(hp, new Vector2(hpLeft + 32, Portrait.Bottom + 14), Color.White, 0.42f, ScreenManager.NumberFont);

            // Pet nook: same cave art, your pet idling in it (empty with a note if you don't have one on)
            spriteBatch.Draw(_portrait, PetBox, Color.White * a);
            if (MiniGolem.Active)
                spriteBatch.Draw(_petSheet, new Vector2(PetBox.Center.X, PetBox.Bottom - 16 - 2.5f * MathF.Sin((float)gameTime.TotalGameTime.TotalSeconds * 3)), new Rectangle((int)(gameTime.TotalGameTime.TotalSeconds / 0.15f) % 4 * 100, 0, 100, 100), Color.White * a, 0f, new Vector2(50, 70), 1.2f, SpriteEffects.None, 0f);
            else if (FlyingPet.Worn != null)
            {
                _flyer.Update((float)gameTime.ElapsedGameTime.TotalSeconds, new Vector2(PetBox.Center.X, PetBox.Center.Y - 4), null, false);
                _flyer.Draw(spriteBatch, 87, a);  // a bit bigger than in a run
            }
            else DrawText("No pet", new Vector2(PetBox.Center.X - ScreenManager.NumberFont.MeasureString("No pet").X * 0.18f, PetBox.Center.Y - 6), Color.Gray, 0.36f, ScreenManager.NumberFont);

            // Slots with their names under them, glow green when what you're carrying fits
            var carrying = _dragging ?? _held;
            for (int s = 0; s < Spots.Length; s++)
            {
                var rect = SlotRectangle(s);
                bool focus = _area == 0 && _index == s;
                bool fits = carrying is ItemId c && Fits(c, s);
                MenuButton.Draw(spriteBatch, _card, rect, (fits ? new Color(140, 255, 160) : focus ? Color.Yellow : Color.White) * a, true, focus);
                string name = s == 2 ? "Augments" : SlotName(Spots[s]);  // one name under both augment spots
                float nameScale = Fit(name, 0.3f, 80), nameX = s == 2 ? (rect.Left + SlotRectangle(3).Right) / 2f : rect.Center.X;
                if (s != 3) DrawText(name, new Vector2(nameX - _backFont.MeasureString(name).X * nameScale / 2, rect.Bottom + 2), focus || _area == 0 && _index == 3 && s == 2 ? Color.Yellow : Color.LightGray, nameScale);
                if (Shop.Equipped(Spots[s]) is ItemId on && on != _dragging)
                {
                    int rim = rect.Width * 9 / 52;
                    var iconArea = new Rectangle(rect.X + rim, rect.Y + rim, rect.Width - rim * 2, rect.Height - rim * 2);  // inside the socket's rim
                    Rarity.DrawGlow(spriteBatch, MenuButton.Inside(iconArea), Rarity.Of(on), a);
                    spriteBatch.Draw(_icons[(int)on], MenuButton.Inside(iconArea), (on == _held ? Color.White * 0.4f : Color.White) * a);
                    Rarity.DrawSparks(spriteBatch, MenuButton.Inside(iconArea), Rarity.Of(on), a);
                }
            }

            // Filter tabs, the picked one lit
            for (int f = 0; f < Filters.Length; f++)
            {
                var tab = FilterRect(f);
                bool on = f == _filter, hot = tab.Contains(VirtualMouse.GetState().Position);
                if (_area == 3 && on) Hud.Glow(spriteBatch, tab.Center.ToVector2(), new Vector2(tab.Width + 24, tab.Height + 18), Color.Cyan * 0.6f * a);  // the arrows are on the tabs
                MenuButton.Draw(spriteBatch, _card, tab, (on ? Color.White : hot ? new Color(170, 185, 220) : new Color(110, 125, 165)) * a, false);
                float tabScale = Fit(Filters[f].Name, 0.28f, tab.Width - 8);
                var tabSize = _backFont.MeasureString(Filters[f].Name) * tabScale;
                DrawText(Filters[f].Name, new Vector2(tab.Center.X - tabSize.X / 2, tab.Center.Y - tabSize.Y / 2), on ? Color.Yellow : Color.LightGray, tabScale);
            }
            _pillX = Hud.Slide(_pillX, FilterRect(_filter).Center.X, (float)gameTime.ElapsedGameTime.TotalSeconds);
            Hud.TabPill(spriteBatch, ScreenManager.MenuFont, new Vector2(_pillX, 101), 30, Controls.UsingPad ? "LB" : "Q", Controls.UsingPad ? "RB" : "E", a);

            // The bag, a full grid of stone cells (empty ones too), the picked one glows cyan
            Hud.ScrollBar(spriteBatch, new Rectangle(BagArea.Right + 4, BagArea.Y + 4, 5, BagArea.Height - 12), _bagScroll, BagRows, (bag.Length + BagColumns - 1) / BagColumns, Color.Lerp(Color.Cyan, Color.White, 0.4f), a);
            for (int spot = _bagScroll * BagColumns; spot < (_bagScroll + BagRows) * BagColumns; spot++)
            {
                var rect = BagRectangle(spot);
                bool focus = _area == 1 && _index == spot && spot < Math.Max(1, bag.Length);
                MenuButton.Draw(spriteBatch, _card, rect, (focus ? Color.White : new Color(120, 135, 175)) * a, false);
                if (spot >= bag.Length || bag[spot].Id == _dragging) continue;
                var inside = new Rectangle(rect.X + 5, rect.Y + 5, rect.Width - 10, rect.Height - 10);  // big icons, easy to tell apart
                Rarity.DrawGlow(spriteBatch, MenuButton.Inside(inside), Rarity.Of(bag[spot].Id), a);
                spriteBatch.Draw(_icons[(int)bag[spot].Id], MenuButton.Inside(inside), (bag[spot].Id == _held ? Color.White * 0.4f : Color.White) * a);
                Rarity.DrawSparks(spriteBatch, MenuButton.Inside(inside), Rarity.Of(bag[spot].Id), a);
            }
            if (bag.Length == 0) DrawText(_filter == 0 ? "Buy more in the Shop!" : "Nothing here yet", new Vector2(BagArea.X + 20, BagArea.Center.Y - 8), Color.Gray, 0.35f);

            // Details under a stone divider: name and level, type, what it does now, the next upgrade
            Divider(spriteBatch, new Rectangle(InfoBox.X, InfoBox.Y - 20, InfoBox.Width, 2), a);  // thin divider like the run stats
            Divider(spriteBatch, new Rectangle(265, 78, 2, 330), a);   // between you and your slots
            Divider(spriteBatch, new Rectangle(358, 78, 2, 218), a);   // between your slots and the bag
            Divider(spriteBatch, new Rectangle(Portrait.X + 20, Portrait.Bottom + 8, Portrait.Width - 40, 2), a);  // under your picture, over the HP
            if (_messageTime > 0) DrawText(_message, new Vector2(InfoBox.X, InfoBox.Y + 4), Color.Yellow, Fit(_message, 0.38f, InfoBox.Width));
            else if (((!Controls.UsingPad && _dragging == null ? _hover : null) ?? _selected) is ItemId sel)  // the mouse hover wins, otherwise the picked one
            {
                var item = Shop.Get(sel);
                int level = Shop.Level(sel);
                string title = $"{item.Name}   Level {level}";
                float titleScale = Fit(title, 0.4f, InfoBox.Width - item.MaxLevel * 22 - 10);  // leaves room for the level gems
                DrawText(title, new Vector2(InfoBox.X, InfoBox.Y), Rarity.Of(sel), titleScale);
                var titleSize = font.MeasureString(item.Name) * titleScale;
                Rarity.DrawSparks(spriteBatch, new Rectangle(InfoBox.X, InfoBox.Y, (int)titleSize.X, (int)titleSize.Y), Rarity.Of(sel), a, 4);
                // Level gems on the right like the shop's upgrade card, owned ones lit in their rarity color, the next one pulses
                // links first so every gem sits on top of them
                Vector2 GemAt(int l) => new Vector2(InfoBox.Right - 10 - (item.MaxLevel - 1 - l) * 22, InfoBox.Y + 10);
                for (int l = 1; l < item.MaxLevel; l++)
                    spriteBatch.Draw(_pixel, new Rectangle((int)GemAt(l).X - 22, (int)GemAt(l).Y - 1, 22, 3), (l < level ? Rarity.Colors[Rarity.TierAt(sel, l + 1)] : new Color(40, 40, 50)) * a);
                for (int l = 0; l < item.MaxLevel && item.MaxLevel > 1; l++)
                {
                    var at = GemAt(l);
                    var color = Rarity.Colors[Rarity.TierAt(sel, l + 1)];
                    float gemSize = 8 * (l == Math.Min(level, item.MaxLevel - 1) ? 1f + 0.12f * MathF.Sin((float)gameTime.TotalGameTime.TotalSeconds * 6) : 1f);
                    if (l < level) spriteBatch.Draw(_glow, at, null, color * 0.5f * a, 0f, new Vector2(_glow.Width / 2f, _glow.Height / 2f), 22f / _glow.Width, SpriteEffects.None, 0f);  // owned ones glow
                    _levelGems.Add((at, gemSize, l <= level ? color : new Color(60, 60, 70), (l == level ? 0.55f : 1f) * a));  // like the shop: the next one see-through
                }
                DrawText($"Type: {SlotName(item.Slot)}", new Vector2(InfoBox.X, InfoBox.Y + 26), Color.Gray, 0.32f);
                const float InfoScale = 0.32f;
                float infoY = InfoBox.Y + 46, lineH = font.LineSpacing * InfoScale;
                foreach (var l in Hud.Wrap(font, item.Show(Shop.Value(sel)), InfoScale, InfoBox.Width)) { DrawText(l, new Vector2(InfoBox.X, infoY), Color.White, InfoScale); infoY += lineH; }
                string next = Shop.IsMaxed(sel) ? "Fully upgraded" : $"Next: {item.Show(item.Values[level])} ({Shop.Price(sel)} gems)";
                foreach (var l in Hud.Wrap(font, next, InfoScale, InfoBox.Width)) { DrawText(l, new Vector2(InfoBox.X, infoY + 4), Color.LightGray, InfoScale); infoY += lineH; }
            }
            else DrawText("Drag gear onto a slot, or pick it up with Enter", new Vector2(InfoBox.X, InfoBox.Y + 30), Color.Gray, Fit("Drag gear onto a slot, or pick it up with Enter", 0.35f, InfoBox.Width));
            if (_levelGems.Count > 0)  // the 3D gems go in between batches, so tooltips and a dragged item still draw over them
            {
                spriteBatch.End();
                foreach (var g in _levelGems) _gem3D.Draw(g.At, g.Size, (float)gameTime.TotalGameTime.TotalSeconds * 2f, g.Tint, g.Alpha);
                _levelGems.Clear();
                spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            }

            // Rock Back button like the other menus
            bool backHot = _area == 2 || BackButton.Contains(VirtualMouse.GetState().Position);
            MenuButton.Draw(spriteBatch, _button, BackButton, MenuButton.Tint(backHot) * a, true, _area == 2);
            var size = _backFont.MeasureString("Back") * 0.5f;
            DrawText("Back", new Vector2(BackButton.Center.X - size.X / 2, BackButton.Center.Y - size.Y / 2), backHot ? Color.Yellow : Color.White, 0.5f, _backFont);

            // The dragged icon follows the mouse
            var mouse = VirtualMouse.GetState().Position;
            if (_dragging is ItemId drag)
            {
                var dragArea = new Rectangle(mouse.X - 24, mouse.Y - 24, 48, 48);
                Rarity.DrawGlow(spriteBatch, dragArea, Rarity.Of(drag), a);
                spriteBatch.Draw(_icons[(int)drag], dragArea, Color.White * a);
            }
            // Controller: RT badge over the picked item, holding RT pops up its overview like a mouse hover
            ItemId? padPick = _area == 0 && _index < Spots.Length ? Shop.Equipped(Spots[_index]) : _area == 1 && _index < bag.Length ? bag[_index].Id : null;
            var pickRect = _area == 0 ? SlotRectangle(Math.Min(_index, Spots.Length - 1)) : BagRectangle(Math.Min(_index, Math.Max(0, bag.Length - 1)));
            if (Controls.UsingPad && _dragging == null && padPick != null)
            {
                Hud.Key(spriteBatch, font, "RT", new Vector2(pickRect.Right - 4, pickRect.Y + 2), a);
                if (GamePad.GetState(PlayerIndex.One).Triggers.Right > 0.5f) { _hover = padPick; mouse = new Point(pickRect.Center.X, pickRect.Bottom); }
            }

            // Quick overview when hovering (not while dragging)
            if (_dragging != null) { }
            else if (_hover is ItemId hover)
            {
                var item = Shop.Get(hover);
                const float scale = 0.3f;
                var lines = Hud.Wrap(font, item.Show(Shop.Value(hover)), scale, 300);  // a few short lines instead of one long one
                float lineH = font.LineSpacing * scale, widest = font.MeasureString(item.Name).X * 0.33f;
                foreach (var l in lines) widest = MathF.Max(widest, font.MeasureString(l).X * scale);
                int tipW = (int)widest + 20, tipH = 32 + (int)(lines.Count * lineH) + 6;
                var tip = new Rectangle(Math.Min(mouse.X + 14, Game1.VirtualWidth - tipW - 8), Math.Min(mouse.Y + 14, Game1.VirtualHeight - tipH - 6), tipW, tipH);
                spriteBatch.Draw(_pixel, tip, new Color(12, 18, 28) * 0.92f * a);  // same tile as the run stats
                spriteBatch.Draw(_pixel, new Rectangle(tip.X, tip.Y, tip.Width, 3), Rarity.Of(hover) * a);  // rarity strip on top
                DrawText(item.Name, new Vector2(tip.X + 10, tip.Y + 7), Rarity.Of(hover), 0.33f);
                for (int l = 0; l < lines.Count; l++) DrawText(lines[l], new Vector2(tip.X + 10, tip.Y + 28 + l * lineH), Color.LightGray, scale);
            }
            spriteBatch.End();
        }

        // Thin cyan line with a lil diamond on each end and one in the middle
        private void Divider(SpriteBatch spriteBatch, Rectangle line, float a)
        {
            spriteBatch.Draw(_pixel, line, Color.Cyan * 0.35f * a);
            bool across = line.Width > line.Height;
            foreach (float f in new[] { 0f, 0.5f, 1f })
            {
                var at = across ? new Vector2(line.X + line.Width * f, line.Center.Y) : new Vector2(line.Center.X, line.Y + line.Height * f);
                float size = f == 0.5f ? 7 : 5;
                spriteBatch.Draw(_pixel, at, null, Color.Cyan * 0.75f * a, MathHelper.PiOver4, new Vector2(0.5f), size, SpriteEffects.None, 0f);
            }
        }

        private void DrawText(string text, Vector2 position, Color color, float scale, SpriteFont font = null)
        {
            font ??= _backFont;  // Pixellari, the original font
            ScreenManager.SpriteBatch.DrawString(font, text, MenuButton.TextPos(position) + new Vector2(2), Color.Black * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
            ScreenManager.SpriteBatch.DrawString(font, text, MenuButton.TextPos(position), color * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
        }
    }
}
