using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    // The notebook (Tab): 가방, 레시피 도감 and 앨범, laid out in the UI layout editor (screens "책 · ...").
    // Each screen is a book picture with painted tabs plus layers on its pages; picture layers are drawn
    // with their editor picture (Resources/BakeUI/book, or BakeUI for the baking icons).
    public sealed partial class BreadAdventure
    {
        private const string BookScreen = "book", BagScreen = "bag", AlbumScreen = "album";
        // "책 · 레시피 도감 (처음 상태)": how locked cards, the prompt and unfound failures look.
        private const string BookEmptyScreen = "book_empty";
        private const int AlbumLimit = 8, AlbumPages = 2;
        private static readonly string[] BookBreadArt =
            { "bread_white", "bread_baguette", "bread_campagne", "bread_croissant", "bread_butter_white", "bread_cake", "bread_strawberry_croissant", "bread_star" };
        private static readonly Color BookDim = new(39 / 255f, 25 / 255f, 21 / 255f, .24f);

        private int bookSelected = -1;
        private float bookScroll, failedScroll, itemScroll;
        [System.NonSerialized] private GUIStyle bookText;
        private readonly Dictionary<string, Texture2D> bookArt = new();

        // ---------- shared ----------

        private Texture2D BookArt(string asset)
        {
            if (string.IsNullOrEmpty(asset)) return null;
            if (bookArt.TryGetValue(asset, out Texture2D tex)) return tex;
            string path = asset == "up_e31f1c3575" ? "BakeUI/book/close"
                : asset.StartsWith("book_") ? "BakeUI/book/" + asset[5..]
                : asset.StartsWith("bake_") ? "BakeUI/" + asset[5..]
                : asset.StartsWith("shop_") ? "BakeUI/" + asset
                : "BakeUI/book/" + asset;
            return bookArt[asset] = Resources.Load<Texture2D>(path);
        }

        private static UiLayout.Layer L(string screen, string id) => UiLayout.Find(screen, id);

        // A layer drawn as itself (its picture, or another one in its place).
        private void BookImage(string screen, string id, string asset = null, Rect? at = null, ScaleMode fit = ScaleMode.StretchToFill)
        {
            UiLayout.Layer layer = L(screen, id);
            if (layer == null || layer.hidden) return;
            Texture2D tex = BookArt(asset ?? layer.asset);
            if (tex == null) return;
            WithOpacity(layer, () => GUI.DrawTexture(at ?? layer.Rect, tex, fit));
        }

        // A text layer; the words are the editor's unless the game gives its own.
        private void BookLabel(string screen, string id, string text = null, Rect? at = null)
        {
            UiLayout.Layer layer = L(screen, id);
            if (layer == null || layer.hidden || layer.type != "text") return;
            LayerLabel(at ?? layer.Rect, text ?? layer.text ?? "", bookText, layer, 1);
        }

        // Slot i of a repeated layer ("card_3", "art_3"...): its own layer, or else the first slot that has
        // one, moved the way the anchor ("card") moves between those two slots.
        private UiLayout.Layer Slot(string screen, string id, int i, string anchor, out Rect rect)
        {
            rect = default;
            UiLayout.Layer own = L(screen, $"{id}_{i}");
            if (own != null) { rect = own.Rect; return own; }
            for (int t = 0; t < 16; t++)
            {
                UiLayout.Layer template = L(screen, $"{id}_{t}");
                if (template == null) continue;
                UiLayout.Layer a = L(screen, $"{anchor}_{t}"), b = L(screen, $"{anchor}_{i}");
                if (a == null || b == null) return null;
                rect = template.Rect;
                rect.position += b.Rect.position - a.Rect.position;
                return template;
            }
            return null;
        }

        private bool BookClicked(Rect rect) => Clicked(rect, rect.Contains(pointer));

        // The book picture, tab words (the painted tabs are buttons) and the close button.
        private void DrawBookFrame(string screen)
        {
            if (bakeTitle == null) SetupBakeStyles();
            bookText ??= BakeStyle(bakeBold, 18, TextAnchor.MiddleCenter);
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), BookDim);
            BookImage(screen, "base");
            for (int i = 0; i < NotebookPages.Length; i++)
            {
                UiLayout.Layer tab = L(screen, "tab_text_" + i);
                if (tab == null) continue;
                BookLabel(screen, "tab_text_" + i);
                if (mode != NotebookPages[i] && BookClicked(tab.Rect)) TurnNotebookPage(NotebookPages[i]);
            }
            BookImage(screen, "close");
            if (L(screen, "close") is UiLayout.Layer close && BookClicked(close.Rect)) CloseOverlay();
        }

        // Mouse-wheel scrolling over an area; returns the clamped scroll.
        private float WheelScroll(Rect area, float scroll, float max)
        {
            if (area.Contains(pointer) && Mouse.current != null)
            {
                float wheel = Mouse.current.scroll.ReadValue().y;
                if (wheel != 0) scroll -= Mathf.Sign(wheel) * 30;
            }
            return Mathf.Clamp(scroll, 0, Mathf.Max(0, max));
        }

        // A scroll bar: the track, and a handle sized and placed by how much of the content shows.
        private void BookScrollBar(string screen, string track, string handle, float shown, float total, float scroll)
        {
            if (total <= shown + 1) return;
            BookImage(screen, track);
            if (L(screen, track) is not UiLayout.Layer t || L(screen, handle) is not UiLayout.Layer h) return;
            float length = Mathf.Max(20, t.h * shown / total), top = t.y + (t.h - length) * scroll / (total - shown);
            BookImage(screen, handle, at: new Rect(h.x, top, h.w, length));
        }

        private static Rect Shifted(Rect r, float dy) => new(r.x, r.y + dy, r.width, r.height);

        // ---------- 레시피 도감 ----------

        private void DrawBook()
        {
            const string s = BookScreen;
            DrawBookFrame(s);
            int known = 0;
            for (int i = 0; i < Recipes.Length; i++)
            {
                if (Slot(s, "card", i, "card", out Rect card) == null) continue;
                bool learned = (progress.learned & (1 << i)) != 0;
                if (learned) known++;
                BookImage(s, "card_" + i, learned ? i == bookSelected ? "book_card_selected" : "book_card_normal" : "book_card_locked", card);
                if (learned)
                {
                    if (Slot(s, "art", i, "card", out Rect art) is UiLayout.Layer artLayer)
                        WithOpacity(artLayer, () => GUI.DrawTexture(art, BookArt(BookBreadArt[i]), ScaleMode.ScaleToFit));
                    if (Slot(s, "name", i, "card", out Rect name) is UiLayout.Layer nameLayer) LayerLabel(name, Recipes[i].Name, bookText, nameLayer, 1);
                    if (BookClicked(card)) { bookSelected = bookSelected == i ? -1 : i; bookScroll = 0; }
                }
                else DrawLockedCard(s, i);
            }
            BookLabel(s, "count", $"발견 {known} / {Recipes.Length}");
            if (bookSelected >= 0) DrawRecipeDetail(s, bookSelected);
            else if (L(BookEmptyScreen, "prompt") != null) BookLabel(BookEmptyScreen, "prompt");
            else BookLabel(s, "title", "빵을 클릭해보세요!");
            DrawFailedFlap(s);
        }

        // A locked card's silhouette, "?" and lock, laid out on the empty-state screen relative to its card
        // there, then placed on the card where the main screen puts it.
        private void DrawLockedCard(string s, int i)
        {
            const string e = BookEmptyScreen;
            if (Slot(s, "card", i, "card", out Rect card) == null) return;
            Rect source = Slot(e, "card", i, "card", out Rect c) != null ? c : card;
            Rect Place(Rect r) => new(card.x + (r.x - source.x), card.y + (r.y - source.y), r.width, r.height);
            string screen = L(e, "card_0") != null ? e : s;
            if (Slot(screen, "silhouette", i, "card", out Rect sil) is UiLayout.Layer silLayer)
            {
                string asset = L(screen, "silhouette_" + i)?.asset ?? "book_silhouette_" + i % 4;
                WithOpacity(silLayer, () => GUI.DrawTexture(screen == e ? Place(sil) : sil, BookArt(asset)));
            }
            if (Slot(screen, "unknown", i, "card", out Rect q) is UiLayout.Layer qLayer)
                LayerLabel(screen == e ? Place(q) : q, qLayer.text is { Length: > 0 } t ? t : "?", bookText, qLayer, 1);
            if (Slot(screen, "lock", i, "card", out Rect lockRect) is UiLayout.Layer lockLayer)
                WithOpacity(lockLayer, () => GUI.DrawTexture(screen == e ? Place(lockRect) : lockRect, BookArt("book_lock")));
        }

        // Right page: name, picture, then the ingredients and techniques in a scrolling area.
        private void DrawRecipeDetail(string s, int index)
        {
            Recipe recipe = Recipes[index];
            BookLabel(s, "title", recipe.Name);
            BookImage(s, "title_line");
            // the picture layer shows one bread in the editor; the selected bread goes in its box
            BookImage(s, "art", BookBreadArt[index], fit: ScaleMode.ScaleToFit);
            UiLayout.Layer area = L(s, "detail_area");
            if (area == null) return;
            Rect view = area.Rect;
            var ingredients = new List<int>();
            for (int i = 0; i < Ingredients.Length; i++) if ((recipe.Ingredients & (1 << i)) != 0) ingredients.Add(i);
            var techniques = new List<int>();
            for (int i = 0; i < Techniques.Length; i++) if ((recipe.Techniques & (1 << i)) != 0) techniques.Add(i);

            // The editor lays out two rows of ingredients; more or fewer rows move the technique part.
            Rect slot0 = L(s, "ingredient_icon_0")?.Rect ?? default, slot3 = L(s, "ingredient_icon_3")?.Rect ?? slot0;
            float rowStep = slot3.y - slot0.y;
            int rows = Mathf.Max(1, (ingredients.Count + 2) / 3);
            float shift = (rows - 2) * rowStep;
            Rect chip0 = L(s, "technique_0")?.Rect ?? view, chip1 = L(s, "technique_1")?.Rect ?? chip0;
            float chipStep = chip1.y - chip0.y;
            float bottom = techniques.Count > 0 ? chip0.y + shift + chipStep * (techniques.Count - 1) + chip0.height
                : (L(s, "ingredient_name_0")?.Rect.yMax ?? view.y) + rowStep * (rows - 1);
            float content = bottom - view.y + 6;
            bookScroll = WheelScroll(view, bookScroll, content - view.height);

            Vector2 offset = new(-view.x, -view.y - bookScroll);
            GUI.BeginGroup(view);
            Rect Move(Rect r) => new(r.x + offset.x, r.y + offset.y, r.width, r.height);
            void Pic(string id, Texture2D tex, Rect r, ScaleMode fit = ScaleMode.StretchToFill)
            {
                UiLayout.Layer layer = L(s, id);
                if (layer == null || layer.hidden || tex == null) return;
                WithOpacity(layer, () => GUI.DrawTexture(Move(r), tex, fit));
            }
            void Words(string id, string text, Rect r)
            {
                UiLayout.Layer layer = L(s, id);
                if (layer != null && !layer.hidden) LayerLabel(Move(r), text, bookText, layer, 1);
            }
            if (L(s, "ingredient_head") is UiLayout.Layer ih) Words("ingredient_head", ih.text, ih.Rect);
            if (L(s, "ingredient_line") is UiLayout.Layer il) Pic("ingredient_line", BookArt(il.asset), il.Rect);
            for (int k = 0; k < ingredients.Count; k++)
            {
                int column = k % 3, row = k / 3;
                if (L(s, "ingredient_icon_" + column) is UiLayout.Layer icon)
                    Pic("ingredient_icon_" + column, BookArt("bake_icon_" + IngredientArt[ingredients[k]]), Shifted(icon.Rect, row * rowStep), ScaleMode.ScaleToFit);
                if (L(s, "ingredient_name_" + column) is UiLayout.Layer name)
                    Words("ingredient_name_" + column, Ingredients[ingredients[k]], Shifted(name.Rect, row * rowStep));
            }
            if (techniques.Count > 0)
            {
                if (L(s, "technique_head") is UiLayout.Layer th) Words("technique_head", th.text, Shifted(th.Rect, shift));
                if (L(s, "technique_line") is UiLayout.Layer tl) Pic("technique_line", BookArt(tl.asset), Shifted(tl.Rect, shift));
                for (int k = 0; k < techniques.Count; k++)
                {
                    float dy = shift + chipStep * k;
                    if (L(s, "technique_0") is UiLayout.Layer chip) Pic("technique_0", BookArt(chip.asset), Shifted(chip.Rect, dy));
                    if (L(s, "technique_text_0") is UiLayout.Layer words) Words("technique_text_0", Techniques[techniques[k]], Shifted(words.Rect, dy));
                }
            }
            GUI.EndGroup();
            BookScrollBar(s, "scroll_track", "scroll_handle", view.height, content, bookScroll);
        }

        // 실패작 컬렉션 on the book's right flap: picture + name per failed bread (layers failed_art_i /
        // failed_name_i), scrolling inside failed_area. Breads without their own layers follow the last two.
        private void DrawFailedFlap(string s)
        {
            BookLabel(s, "failed_title");
            BookImage(s, "failed_line");
            if (L(s, "failed_area") is not UiLayout.Layer area || L(s, "failed_art_0") is not UiLayout.Layer first) return;
            Rect view = area.Rect;
            UiLayout.Layer ArtOf(int i, out Rect r) => FailedSlot(s, "failed_art_", i, out r);
            UiLayout.Layer NameOf(int i, out Rect r) => FailedSlot(s, "failed_name_", i, out r);
            float content = 0;
            for (int i = 0; i < FailedBreads.Length; i++)
            {
                if (ArtOf(i, out Rect a) != null) content = Mathf.Max(content, a.yMax - view.y);
                if (NameOf(i, out Rect n) != null) content = Mathf.Max(content, n.yMax - view.y);
            }
            content += 6;
            failedScroll = WheelScroll(view, failedScroll, content - view.height);
            GUI.BeginGroup(view);
            for (int i = 0; i < FailedBreads.Length; i++)
            {
                bool found = (progress.failures & (1 << i)) != 0;
                Rect Local(Rect r) => new(r.x - view.x, r.y - view.y - failedScroll, r.width, r.height);
                if (!found && FailedSlot(BookEmptyScreen, "failed_silhouette_", i, out Rect ls) is UiLayout.Layer locked)
                {
                    WithOpacity(locked, () => GUI.DrawTexture(Local(ls), BookArt(locked.asset), ScaleMode.ScaleToFit));
                    if (FailedSlot(BookEmptyScreen, "failed_unknown_", i, out Rect lq) is UiLayout.Layer q) LayerLabel(Local(lq), q.text ?? "???", bookText, q, 1);
                    if (FailedSlot(BookEmptyScreen, "failed_mark_", i, out Rect lm) is UiLayout.Layer mark) LayerLabel(Local(lm), mark.text ?? "?", bookText, mark, 1);
                    continue;
                }
                if (ArtOf(i, out Rect a) is UiLayout.Layer art)
                {
                    // A found failure shows the burnt picture of the bread it came from (the one on the result page).
                    int from = found ? progress.failedFrom[i] : -1;
                    Texture picture = from >= 0 ? BurntArt(from) : null;
                    picture ??= BookArt(found ? art.asset : "book_silhouette_failed");
                    WithOpacity(art, () => GUI.DrawTexture(Local(a), picture, ScaleMode.ScaleToFit));
                }
                if (NameOf(i, out Rect n) is UiLayout.Layer name)
                    LayerLabel(Local(n), found ? FailedName(i, progress.failedFrom[i]) : "???", bookText, name, 1);
            }
            GUI.EndGroup();
            BookScrollBar(s, "failed_track", "failed_handle", view.height, content, failedScroll);
        }

        private Texture2D BurntArt(int recipe)
        {
            string name = "result_" + recipe + "_burnt";
            if (!bakeArt.TryGetValue(name, out Texture2D texture))
                bakeArt[name] = texture = Resources.Load<Texture2D>("BakeUI/" + name);
            return texture;
        }

        // Slot i of the failed list: its own layer, or the previous slot moved on by the last step.
        private static UiLayout.Layer FailedSlot(string s, string prefix, int i, out Rect rect)
        {
            rect = default;
            if (L(s, prefix + i) is UiLayout.Layer own) { rect = own.Rect; return own; }
            int last = i - 1;
            while (last >= 0 && L(s, prefix + last) == null) last--;
            if (last < 0) return null;
            UiLayout.Layer template = L(s, prefix + last), before = last > 0 ? L(s, prefix + (last - 1)) : null;
            float step = before != null ? template.y - before.y : template.h + 60;
            rect = template.Rect;
            rect.y += step * (i - last);
            return template;
        }

        // ---------- 가방 ----------

        private void DrawBag()
        {
            const string s = BagScreen;
            DrawBookFrame(s);
            // Outfits aren't made yet: the editor's words stand in the list.
            BookLabel(s, "clothes_title");
            BookImage(s, "clothes_line");
            BookLabel(s, "clothes_name_0");

            BookLabel(s, "items_title");
            BookImage(s, "items_line");
            DrawBagItems(s);

            BookLabel(s, "pets_title");
            BookImage(s, "pets_line");
            BookImage(s, "pets_divider");
            for (int k = 0; k < PetKinds.Length; k++) DrawPetBlock(s, k);
        }

        // Items in the editor's grid (three across); past the sixth they continue below and scroll.
        private void DrawBagItems(string s)
        {
            var items = new List<(string art, string name)>();
            // One card per 시식용 빵, showing the bread it is.
            for (int k = 0; k < progress.samples; k++)
            {
                int bread = k < progress.sampleBreads.Count ? progress.sampleBreads[k] : -1;
                items.Add((bread >= 0 && bread < BookBreadArt.Length ? BookBreadArt[bread] : "book_item_sample", "시식용 빵"));
            }
            if (progress.treats > 0) items.Add(("shop_pet_treat", $"펫 간식 {progress.treats}"));
            if (HasBaitDish) items.Add(("shop_bait_plate", "빵 미끼 접시"));
            if (L(s, "items_area") is not UiLayout.Layer area) return;
            if (items.Count == 0) { CenteredNote(s, "items_area", "item_name_0", "가진 아이템이 없어요"); return; }
            UiLayout.Layer first = L(s, "item_0"), below = L(s, "item_3") ?? first;
            if (first == null) return;
            float rowStep = below.y - first.y;
            if (rowStep <= 0) rowStep = first.h + 8;
            int rows = (items.Count + 2) / 3;
            float content = first.y - area.y + rowStep * (rows - 1) + first.h + 6;
            Rect view = area.Rect;
            itemScroll = WheelScroll(view, itemScroll, content - view.height);
            GUI.BeginGroup(view);
            for (int k = 0; k < items.Count; k++)
            {
                int column = k % 3, row = k / 3;
                float dy = row * rowStep - itemScroll;
                Rect Local(Rect r) => new(r.x - view.x, r.y - view.y + dy, r.width, r.height);
                if (Slot(s, "item", column, "item", out Rect panel) is UiLayout.Layer panelLayer)
                    WithOpacity(panelLayer, () => GUI.DrawTexture(Local(panel), BookArt("book_cream_panel")));
                if (Slot(s, "item_icon", column, "item", out Rect icon) is UiLayout.Layer iconLayer)
                    WithOpacity(iconLayer, () => GUI.DrawTexture(Local(icon), BookArt(items[k].art), ScaleMode.ScaleToFit));
                if (Slot(s, "item_name", column, "item", out Rect name) is UiLayout.Layer nameLayer)
                    LayerLabel(Local(name), items[k].name, bookText, nameLayer, 1);
            }
            GUI.EndGroup();
            BookScrollBar(s, "items_track", "items_handle", view.height, content, itemScroll);
        }

        // A short note centred in an area, in the lettering of another layer (e.g. an item name).
        private void CenteredNote(string s, string area, string lettering, string text)
        {
            if (L(s, area) is not UiLayout.Layer a || L(s, lettering) is not UiLayout.Layer look) return;
            var centred = new UiLayout.Layer { size = look.size + 2, font = look.font, color = look.color, align = "center", valign = "middle" };
            LayerLabel(a.Rect, text, bookText, centred, 1);
        }

        private void DrawPetBlock(string s, int k)
        {
            bool owned = (progress.pets & (1 << k)) != 0;
            UiLayout.Layer spot = L(s, "pet_unknown_" + k);
            if (!owned)
            {
                BookLabel(s, "pet_name_" + k, "???");
                if (spot is { hidden: false }) LayerLabel(spot.Rect, "?", bookText, spot, 1);
                return;
            }
            // the pet itself, breathing (its Idle animation), where the "?" was
            if (spot != null && PetPreview(k) is Texture preview)
            {
                float size = Mathf.Max(spot.w, spot.h) * 1.7f;
                GUI.DrawTexture(new Rect(spot.Rect.center.x - size / 2, spot.Rect.center.y - size / 2, size, size), preview, ScaleMode.ScaleToFit);
            }
            float fullness = progress.petFullness[k];
            BookLabel(s, "pet_name_" + k, progress.petNames[k] + (fullness < HungryLevel ? " (배고파요)" : ""));
            float affinity = Mathf.Clamp01(progress.petBond[k] / 100f);
            BookLabel(s, "pet_affinity_" + k, $"애정도 {Mathf.RoundToInt(affinity * 100)}%");
            BookImage(s, "pet_bar_" + k);
            if (L(s, "pet_bar_" + k) is UiLayout.Layer bar && affinity > 0)
                BookImage(s, "pet_fill_" + k, at: new Rect(bar.x, bar.y, bar.w * affinity, bar.h));
            bool walking = progress.activePet == k;
            // A treat always counts toward 애정도, even on a full tummy (until 애정도 is full and so is the tummy).
            bool canFeed = progress.treats > 0 && (fullness < 100 || progress.petBond[k] < 100);
            if (PetButton(s, k, 0, "간식 주기", canFeed)) FeedPet(k);
            if (PetButton(s, k, 1, "펫 두기", walking)) SetActivePet(-1);
            if (PetButton(s, k, 2, walking ? "산책 중" : "산책 하기", !walking)) SetActivePet(k);
        }

        private bool PetButton(string s, int pet, int button, string caption, bool enabled)
        {
            UiLayout.Layer layer = L(s, $"pet_button_{pet}_{button}");
            if (layer == null || layer.hidden) return false;
            Color previous = GUI.color;
            bool hovered = enabled && layer.Rect.Contains(pointer);
            GUI.color = !enabled ? new Color(1, 1, 1, .45f) : hovered ? new Color(1, .96f, .9f) : Color.white;
            GUI.DrawTexture(layer.Rect, BookArt(layer.asset));
            BookLabel(s, $"pet_button_text_{pet}_{button}", caption);
            GUI.color = previous;
            return enabled && Clicked(layer.Rect, hovered);
        }

        // ---------- pet previews ----------
        // Each owned pet stands on a little stage far below the world, in front of its own camera that
        // renders into a texture while the bag is open (layer 31, so no other camera draws it up close).

        // Turning to a page starts it fresh: nothing picked, scrolled to the top.
        private void ResetBookPage()
        {
            bookSelected = -1;
            bookScroll = failedScroll = itemScroll = 0;
        }

        private const int PreviewLayer = 31;
        private PetPreviewSet petPreviewSet;
        private Camera[] petPreviewCameras;
        private RenderTexture[] petPreviewTextures;
        private int petPreviewFrame = -10;

        private Texture PetPreview(int kind)
        {
            petPreviewSet ??= Resources.Load<PetPreviewSet>("PetPreviewSet");
            if (petPreviewSet == null || petPreviewSet.models == null || kind < 0 || kind >= petPreviewSet.models.Length || kind >= PetKinds.Length || petPreviewSet.models[kind] == null) return null;

            // The preview asset can be reloaded/expanded while this component is alive.
            // Keep the cached arrays in sync with its current model count before indexing.
            int count = petPreviewSet.models.Length;
            if (petPreviewCameras == null || petPreviewCameras.Length != count)
            {
                var resized = new Camera[count];
                if (petPreviewCameras != null) System.Array.Copy(petPreviewCameras, resized, Mathf.Min(petPreviewCameras.Length, count));
                petPreviewCameras = resized;
            }
            if (petPreviewTextures == null || petPreviewTextures.Length != count)
            {
                var resized = new RenderTexture[count];
                if (petPreviewTextures != null) System.Array.Copy(petPreviewTextures, resized, Mathf.Min(petPreviewTextures.Length, count));
                petPreviewTextures = resized;
            }
            if (petPreviewCameras[kind] == null) BuildPetStage(kind);
            if (petPreviewCameras[kind] == null || petPreviewTextures[kind] == null) return null;
            petPreviewCameras[kind].enabled = true;
            petPreviewFrame = Time.frameCount;
            return petPreviewTextures[kind];
        }

        private void BuildPetStage(int kind)
        {
            var stage = new GameObject("펫 미리보기 " + PetKinds[kind]).transform;
            stage.position = new Vector3(kind * 20, -1000, 0);
            GameObject pet = Instantiate(petPreviewSet.models[kind], stage, false);
            pet.transform.localRotation = Quaternion.Euler(0, 180, 0); // face the camera
            foreach (Transform t in pet.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PreviewLayer;
            Material material = petPreviewSet.materials != null && kind < petPreviewSet.materials.Length ? petPreviewSet.materials[kind] : null;
            if (material != null)
                foreach (Renderer r in pet.GetComponentsInChildren<Renderer>()) r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, _ => material);
            Animator animator = pet.GetComponentInChildren<Animator>() ?? pet.AddComponent<Animator>();
            if (petPreviewSet.controllers != null && kind < petPreviewSet.controllers.Length) animator.runtimeAnimatorController = petPreviewSet.controllers[kind];
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            Bounds bounds = new(pet.transform.position + Vector3.up * .5f, Vector3.one);
            foreach (Renderer r in pet.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
            var light = new GameObject("빛", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(stage, false);
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(35, 200, 0);
            light.intensity = 1.1f;
            light.cullingMask = 1 << PreviewLayer;

            var texture = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { name = "Pet preview " + kind };
            var camera = new GameObject("카메라", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(stage, false);
            float height = bounds.size.y;
            camera.fieldOfView = 28;
            float distance = height * .62f / Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            camera.transform.position = bounds.center + new Vector3(0, height * .08f, -distance);
            camera.transform.LookAt(bounds.center);
            camera.cullingMask = 1 << PreviewLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0, 0, 0, 0);
            camera.targetTexture = texture;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = distance + height * 3;
            petPreviewCameras[kind] = camera;
            petPreviewTextures[kind] = texture;
        }

        // Cameras stop rendering once the bag is closed (called every frame from Update).
        private void IdlePetPreviews()
        {
            if (petPreviewCameras == null || Time.frameCount - petPreviewFrame <= 2) return;
            foreach (Camera c in petPreviewCameras) if (c != null) c.enabled = false;
        }

        // ---------- 앨범 ----------
        // The painted frames on album.png are filled in the order photos were taken (left page top, left
        // bottom, right top, right bottom; two spreads, eight photos). An empty frame shows its editor words.
        private static readonly Rect[] PhotoWindows =
            { new(375, 196, 231, 135), new(375, 393, 231, 135), new(706, 196, 231, 135), new(706, 393, 231, 135) };

        private void DrawAlbum()
        {
            const string s = AlbumScreen;
            DrawBookFrame(s);
            if (!string.IsNullOrEmpty(albumSelected))
            {
                // a photo opened big over both pages; a click anywhere goes back
                Rect spread = new(300, 120, 690, 440);
                GUI.DrawTexture(spread, AlbumTexture(albumSelected), ScaleMode.ScaleToFit);
                LayerLabel(new Rect(300, 560, 690, 26), File.GetLastWriteTime(albumSelected).ToString("yyyy.MM.dd  HH:mm") + "   ·   누르면 돌아가요",
                    bookText, L(s, "page"), 1);
                if (pointerUp && spread.Contains(pointer)) { albumSelected = null; pointerUp = false; }
                return;
            }
            albumPage = Mathf.Clamp(albumPage, 0, AlbumPages - 1);
            for (int i = 0; i < AlbumPageSize; i++)
            {
                int index = albumPage * AlbumPageSize + i;
                Rect window = PhotoWindow(s, i);
                if (index < albumPhotos.Length)
                {
                    string path = albumPhotos[index];
                    GUI.DrawTexture(window, AlbumTexture(path), ScaleMode.ScaleAndCrop);
                    if (pointerUp && window.Contains(pointer)) { albumSelected = path; pointerUp = false; }
                }
                else BookLabel(s, "photo_empty_" + i);
            }
            BookLabel(s, "page", $"{albumPage + 1} / {AlbumPages}");
            if (albumPage > 0) BookImage(s, "page_prev");
            if (albumPage < AlbumPages - 1) BookImage(s, "page_next");
            if (albumPage > 0 && L(s, "page_prev") is UiLayout.Layer prev && BookClicked(Grow(prev.Rect, 10))) albumPage--;
            if (albumPage < AlbumPages - 1 && L(s, "page_next") is UiLayout.Layer next && BookClicked(Grow(next.Rect, 10))) albumPage++;
        }

        // The painted frame window that holds the empty-frame words of slot i (the words can be moved).
        private static Rect PhotoWindow(string s, int i)
        {
            if (L(s, "photo_empty_" + i) is not UiLayout.Layer words) return PhotoWindows[i];
            Vector2 c = words.Rect.center;
            Rect best = PhotoWindows[0];
            foreach (Rect w in PhotoWindows) if ((w.center - c).sqrMagnitude < (best.center - c).sqrMagnitude) best = w;
            return best;
        }

        private static Rect Grow(Rect r, float by) => new(r.x - by, r.y - by, r.width + by * 2, r.height + by * 2);
    }
}
