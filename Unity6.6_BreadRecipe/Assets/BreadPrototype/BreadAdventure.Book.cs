using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    // The notebook (Tab): 가방, 레시피 도감 (+ 실패작 컬렉션) and 앨범, laid out in the UI layout editor
    // (screens "책 · ..."; UI_Editor/tools/make_book_screens.py made them from the Figma "책(TAB)" page).
    // Each screen is a book picture with painted tabs plus layers on its pages; image layers are drawn
    // with their editor picture (Resources/BakeUI/book, or BakeUI for the baking icons).
    public sealed partial class BreadAdventure
    {
        private const string BookScreen = "book", FailedScreen = "book_failed", BagScreen = "bag", AlbumScreen = "album", AlbumEmptyScreen = "album_empty";
        private static readonly string[] BookBreadArt =
            { "bread_white", "bread_baguette", "bread_campagne", "bread_croissant", "bread_butter_white", "bread_cake", "bread_strawberry_croissant", "bread_star" };
        private static readonly Color BookDim = new(39 / 255f, 25 / 255f, 21 / 255f, .24f);

        private int bookSelected = -1, failedSelected = -1;
        private bool bookFailed;
        private float bookScroll;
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

        private void BookLabel(string screen, string id, string text, Rect? at = null)
        {
            UiLayout.Layer layer = L(screen, id);
            if (layer == null || layer.hidden || layer.type != "text") return;
            LayerLabel(at ?? layer.Rect, text, bookText, layer, 1);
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
                BookLabel(screen, "tab_text_" + i, NotebookTitles[i]);
                if (mode != NotebookPages[i] && BookClicked(tab.Rect)) TurnNotebookPage(NotebookPages[i]);
            }
            BookImage(screen, "close");
            if (L(screen, "close") is UiLayout.Layer close && BookClicked(close.Rect)) CloseOverlay();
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

        // ---------- 레시피 도감 ----------

        private void DrawBook()
        {
            if (bookFailed) { DrawFailedCollection(); return; }
            const string s = BookScreen;
            DrawBookFrame(s);
            int known = 0;
            if (bookSelected < 0 || (progress.learned & (1 << bookSelected)) == 0)
                bookSelected = System.Array.FindIndex(Recipes, r => (progress.learned & (1 << System.Array.IndexOf(Recipes, r))) != 0);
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
                    if (BookClicked(card) && bookSelected != i) { bookSelected = i; bookScroll = 0; }
                }
                else DrawLockedCard(s, i);
            }
            BookLabel(s, "count", $"발견 {known} / {Recipes.Length}");
            BookImage(s, "ribbon");
            BookLabel(s, "ribbon_text", "실패작 컬렉션");
            if (L(s, "ribbon") is UiLayout.Layer ribbon && BookClicked(ribbon.Rect)) { bookFailed = true; failedSelected = -1; }
            if (bookSelected >= 0) DrawRecipeDetail(s, bookSelected);
            else BookLabel(s, "title", "???");
        }

        private void DrawLockedCard(string s, int i)
        {
            if (Slot(s, "silhouette", i, "card", out Rect sil) is UiLayout.Layer silLayer)
            {
                // per-slot silhouettes vary in shape; slots without their own reuse the shapes in turn
                string asset = L(s, "silhouette_" + i)?.asset ?? (s == FailedScreen ? "book_silhouette_failed" : "book_silhouette_" + i % 4);
                WithOpacity(silLayer, () => GUI.DrawTexture(sil, BookArt(asset)));
            }
            if (Slot(s, "unknown", i, "card", out Rect q) is UiLayout.Layer qLayer) LayerLabel(q, "?", bookText, qLayer, 1);
            if (Slot(s, "lock", i, "card", out Rect lockRect) is UiLayout.Layer lockLayer)
                WithOpacity(lockLayer, () => GUI.DrawTexture(lockRect, BookArt("book_lock")));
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

            // The editor lays out two rows of ingredients; rows shift the technique part up or down.
            Rect slot0 = L(s, "ingredient_icon_0")?.Rect ?? default, slot3 = L(s, "ingredient_icon_3")?.Rect ?? slot0;
            float rowStep = slot3.y - slot0.y;
            int rows = Mathf.Max(1, (ingredients.Count + 2) / 3);
            float shift = (rows - 2) * rowStep;
            Rect lastChip = L(s, "technique_0")?.Rect ?? view, chip1 = L(s, "technique_1")?.Rect ?? lastChip;
            float chipStep = chip1.y - lastChip.y;
            float bottom = techniques.Count > 0 ? lastChip.y + shift + chipStep * (techniques.Count - 1) + lastChip.height
                : (L(s, "ingredient_name_0")?.Rect.yMax ?? view.y) + rowStep * (rows - 1);
            float content = bottom - view.y + 6;
            float maxScroll = Mathf.Max(0, content - view.height);
            if (view.Contains(pointer) && Mouse.current != null)
            {
                float wheel = Mouse.current.scroll.ReadValue().y;
                if (wheel != 0) bookScroll = Mathf.Clamp(bookScroll - Mathf.Sign(wheel) * 28, 0, maxScroll);
            }
            bookScroll = Mathf.Clamp(bookScroll, 0, maxScroll);

            Vector2 offset = new(-view.x, -view.y - bookScroll);
            GUI.BeginGroup(view);
            Rect Move(Rect r, float dy = 0) => new(r.x + offset.x, r.y + offset.y + dy, r.width, r.height);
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

        private static Rect Shifted(Rect r, float dy) => new(r.x, r.y + dy, r.width, r.height);

        // ---------- 실패작 컬렉션 ----------

        private static readonly string FailedHow = "재료나 기술을 잘못 고르면 발견해요.";

        private void DrawFailedCollection()
        {
            const string s = FailedScreen;
            DrawBookFrame(s);
            int known = 0;
            for (int i = 0; i < 8; i++)
            {
                if (Slot(s, "card", i, "card", out Rect card) == null) continue;
                bool found = i < FailedBreads.Length && (progress.failures & (1 << i)) != 0;
                if (found) { known++; if (failedSelected < 0) failedSelected = i; }
                BookImage(s, "card_" + i, found ? i == failedSelected ? "book_card_selected" : "book_card_normal" : "book_card_locked", card);
                if (!found) { DrawLockedCard(s, i); continue; }
                if (Slot(s, "art", i, "card", out Rect art) is UiLayout.Layer artLayer)
                    WithOpacity(artLayer, () => GUI.DrawTexture(art, BookArt("book_burnt_toast"), ScaleMode.ScaleToFit));
                if (Slot(s, "name", i, "card", out Rect name) is UiLayout.Layer nameLayer) LayerLabel(name, FailedBreads[i], bookText, nameLayer, 1);
                if (BookClicked(card)) failedSelected = i;
            }
            BookLabel(s, "count", $"발견 {known} / {FailedBreads.Length}");
            BookImage(s, "ribbon");
            BookLabel(s, "ribbon_text", "레시피 도감으로 돌아가기");
            if (L(s, "ribbon") is UiLayout.Layer ribbon && BookClicked(ribbon.Rect)) bookFailed = false;
            BookLabel(s, "title", "실패작 컬렉션");
            BookImage(s, "title_line");
            if (failedSelected >= 0)
            {
                BookImage(s, "art", "book_burnt_toast", fit: ScaleMode.ScaleToFit);
                BookLabel(s, "name", FailedBreads[failedSelected]);
                BookLabel(s, "description", FailedHow);
            }
            else BookLabel(s, "description", "아직 발견한 실패작이 없어요.");
        }

        // ---------- 가방 ----------

        private void DrawBag()
        {
            const string s = BagScreen;
            DrawBookFrame(s);
            // Outfits aren't made yet.
            BookLabel(s, "clothes_title", "옷");
            BookImage(s, "clothes_line");
            CenteredNote(s, "clothes_area", "clothes_name_0", "옷은 준비 중이에요");

            BookLabel(s, "items_title", "아이템");
            BookImage(s, "items_line");
            var items = new List<(string art, string name)>();
            if (progress.samples > 0) items.Add(("book_item_sample", $"시식용 빵 {progress.samples}"));
            if (progress.treats > 0) items.Add(("shop_pet_treat", $"펫 간식 {progress.treats}"));
            if (HasBaitDish) items.Add(("shop_bait_plate", "빵 미끼 접시"));
            if (items.Count == 0) CenteredNote(s, "items_area", "item_name_0", "가진 아이템이 없어요");
            for (int k = 0; k < items.Count; k++)
            {
                if (Slot(s, "item", k, "item", out Rect panel) is not UiLayout.Layer panelLayer) break;
                WithOpacity(panelLayer, () => GUI.DrawTexture(panel, BookArt("book_cream_panel")));
                if (Slot(s, "item_icon", k, "item", out Rect icon) is UiLayout.Layer iconLayer)
                    WithOpacity(iconLayer, () => GUI.DrawTexture(icon, BookArt(items[k].art), ScaleMode.ScaleToFit));
                if (Slot(s, "item_name", k, "item", out Rect name) is UiLayout.Layer nameLayer) LayerLabel(name, items[k].name, bookText, nameLayer, 1);
            }

            BookLabel(s, "pets_title", "펫");
            BookImage(s, "pets_line");
            BookImage(s, "pets_divider");
            for (int k = 0; k < PetKinds.Length; k++) DrawPetBlock(s, k);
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
            if (Slot(s, "pet_face", k, "pet_name", out Rect face) is UiLayout.Layer faceLayer)
                WithOpacity(faceLayer, () => GUI.DrawTexture(face, BookArt("book_pet_face")));
            if (!owned)
            {
                BookLabel(s, "pet_name_" + k, "???");
                if (Slot(s, "pet_unknown", k, "pet_name", out Rect q) is UiLayout.Layer qLayer) LayerLabel(q, "?", bookText, qLayer, 1);
                return;
            }
            float fullness = progress.petFullness[k];
            BookLabel(s, "pet_name_" + k, progress.petNames[k] + (fullness < HungryLevel ? " (배고파요)" : ""));
            float affinity = Mathf.Clamp01(progress.petAffinity[k] / (float)BaitsToBefriend);
            BookLabel(s, "pet_affinity_" + k, $"애정도 {Mathf.RoundToInt(affinity * 100)}%");
            BookImage(s, "pet_bar_" + k);
            if (L(s, "pet_bar_" + k) is UiLayout.Layer bar && affinity > 0)
                BookImage(s, "pet_fill_" + k, at: new Rect(bar.x, bar.y, bar.w * affinity, bar.h));
            bool walking = progress.activePet == k;
            bool canFeed = (progress.treats > 0 || progress.samples > 0) && fullness < 100;
            if (PetButton(s, k, 0, "간식 주기", canFeed)) FeedPet(k, progress.treats > 0);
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

        // ---------- 앨범 ----------

        private void DrawAlbum()
        {
            if (albumPhotos.Length == 0)
            {
                DrawBookFrame(AlbumEmptyScreen);
                BookLabel(AlbumEmptyScreen, "empty_left", L(AlbumEmptyScreen, "empty_left")?.text ?? "");
                BookLabel(AlbumEmptyScreen, "empty_right", L(AlbumEmptyScreen, "empty_right")?.text ?? "");
                return;
            }
            const string s = AlbumScreen;
            DrawBookFrame(s);
            if (albumSelected != null)
            {
                // a photo opened big over both pages; a click anywhere goes back
                Rect spread = new(300, 120, 690, 440);
                GUI.DrawTexture(spread, AlbumTexture(albumSelected), ScaleMode.ScaleToFit);
                LayerLabel(new Rect(300, 560, 690, 26), File.GetLastWriteTime(albumSelected).ToString("yyyy.MM.dd  HH:mm") + "   ·   누르면 돌아가요",
                    bookText, L(s, "page"), 1);
                if (pointerUp && spread.Contains(pointer)) { albumSelected = null; pointerUp = false; }
                return;
            }
            int start = albumPage * AlbumPageSize;
            for (int i = 0; i < AlbumPageSize && start + i < albumPhotos.Length; i++)
            {
                if (Slot(s, "photo", i, "photo", out Rect cell) is not UiLayout.Layer layer || layer.hidden) continue;
                string path = albumPhotos[start + i];
                WithOpacity(layer, () => GUI.DrawTexture(cell, AlbumTexture(path), ScaleMode.ScaleAndCrop));
                if (pointerUp && cell.Contains(pointer)) { albumSelected = path; pointerUp = false; }
            }
            int pages = (albumPhotos.Length - 1) / AlbumPageSize + 1;
            BookLabel(s, "page", $"{albumPage + 1} / {pages}");
            if (albumPage > 0) BookImage(s, "page_prev");
            if (albumPage < pages - 1) BookImage(s, "page_next");
            if (albumPage > 0 && L(s, "page_prev") is UiLayout.Layer prev && BookClicked(Grow(prev.Rect, 10))) albumPage--;
            if (albumPage < pages - 1 && L(s, "page_next") is UiLayout.Layer next && BookClicked(Grow(next.Rect, 10))) albumPage++;
        }

        private static Rect Grow(Rect r, float by) => new(r.x - by, r.y - by, r.width + by * 2, r.height + by * 2);
    }
}
