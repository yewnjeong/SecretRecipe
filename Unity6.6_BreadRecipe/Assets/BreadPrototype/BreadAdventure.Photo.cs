using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    // Photo mode (P): the world pauses, the HUD hides and a free camera orbits a movable focus point.
    // Photos are kept only inside the game's data folder and shown on the notebook's album page.
    public sealed partial class BreadAdventure
    {
        private const int AlbumPageSize = 6;
        private float photoYaw, photoPitch, photoDistance;
        private Vector3 photoFocus;
        private bool photoCapturing;
        private float photoFlashUntil;
        private string[] albumPhotos = System.Array.Empty<string>();
        private readonly Dictionary<string, Texture2D> albumTextures = new();
        private int albumPage;
        private string albumSelected;

        private static string PhotoFolder => Path.Combine(Application.persistentDataPath, "Photos");

        private void EnterPhotoMode()
        {
            photoYaw = cameraYaw;
            photoPitch = 14 + (cameraPitch - 22) * .75f;
            photoDistance = 4.5f;
            photoFocus = hero.position + Vector3.up * .9f;
            photoFlashUntil = 0;
            mode = ScreenMode.Photo;
        }

        private void UpdatePhotoMode(Keyboard keys)
        {
            if (photoCapturing) return;
            if (keys?.escapeKey.wasPressedThisFrame == true)
            {
                mode = ScreenMode.Explore;
                return;
            }
            Mouse mouse = Mouse.current;
            UpdateCameraInput();
            if (mouse != null && cameraCursorLocked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                photoYaw = Mathf.Repeat(photoYaw + delta.x * MouseLookSensitivity, 360);
                photoPitch = Mathf.Clamp(photoPitch - delta.y * MouseLookSensitivity, -15, 80);
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > .01f) photoDistance = Mathf.Clamp(photoDistance - Mathf.Sign(scroll) * .5f, 1.2f, 10);
            }
            if (keys != null)
            {
                float x = Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed);
                float z = Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed);
                Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Vector3 next = photoFocus + Vector3.ClampMagnitude(right * x + forward * z, 1) * (3 * Time.unscaledDeltaTime);
                // Keep the focus near the player, and inside the walls when indoors.
                Vector3 fromHero = Vector3.ClampMagnitude(Flat(next - hero.position), 7);
                next = new Vector3(hero.position.x + fromHero.x, next.y, hero.position.z + fromHero.z);
                if (room != Room.Village)
                {
                    Vector3 origin = area.position;
                    next.x = Mathf.Clamp(next.x, origin.x + roomMin.x + .3f, origin.x + roomMax.x - .3f);
                    next.z = Mathf.Clamp(next.z, origin.z + roomMin.y + .3f, origin.z + roomMax.y - .3f);
                }
                photoFocus = next;
            }
            // F2 opens photo mode from exploring and, once inside, takes the shot (as in Minecraft).
            if (keys?.f2Key.wasPressedThisFrame == true) StartCoroutine(TakePhoto());
        }

        private IEnumerator TakePhoto()
        {
            photoCapturing = true;
            yield return null;                       // let one frame render without the photo-mode hints
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Directory.CreateDirectory(PhotoFolder);
                string path = Path.Combine(PhotoFolder, System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                albumTextures[path] = shot;
                RefreshAlbum();
                Notify("찰칵! 앨범에 저장했어요.  Tab → 앨범");
            }
            catch (IOException)
            {
                Destroy(shot);
                Notify("사진을 저장하지 못했어요.");
            }
            photoFlashUntil = Now + .25f;
            photoCapturing = false;
        }

        private void RefreshAlbum()
        {
            albumPhotos = Directory.Exists(PhotoFolder) ? Directory.GetFiles(PhotoFolder, "*.png") : System.Array.Empty<string>();
            System.Array.Sort(albumPhotos);
            System.Array.Reverse(albumPhotos);
            albumPage = Mathf.Clamp(albumPage, 0, Mathf.Max(0, (albumPhotos.Length - 1) / AlbumPageSize));
        }

        private Texture2D AlbumTexture(string path)
        {
            if (albumTextures.TryGetValue(path, out Texture2D texture)) return texture;
            texture = new Texture2D(2, 2);
            try { texture.LoadImage(File.ReadAllBytes(path)); }
            catch (IOException) { }
            return albumTextures[path] = texture;
        }

        private void DrawPhotoMode()
        {
            if (photoCapturing) return;
            if (Now < photoFlashUntil)
                Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(1, 1, 1, Mathf.InverseLerp(photoFlashUntil, photoFlashUntil - .25f, Now) * .85f));
            Panel(new Rect(22, 22, 220, 50));
            Label(42, 30, 190, 34, "사진 모드", textStyle);
            Panel(new Rect(190, 652, 900, 44));
            Label(206, 658, 870, 32, cameraReleased ? "게임 화면을 클릭해 카메라 조작 재개"
                : "마우스  회전     휠  확대·축소     WASD  구도 이동     F2  찰칵     Esc  나가기", smallStyle);
            if (Now < noticeUntil)
            {
                Panel(new Rect(381, 583, 518, 50));
                Label(394, 589, 492, 38, notice, centeredStyle);
            }
        }

        private void DrawAlbum()
        {
            DrawNotebook();
            if (albumSelected != null)
            {
                Texture2D photo = AlbumTexture(albumSelected);
                GUI.DrawTexture(new Rect(196, 140, 888, 450), photo, ScaleMode.ScaleToFit);
                Label(196, 598, 500, 34, File.GetLastWriteTime(albumSelected).ToString("yyyy.MM.dd  HH:mm"), smallStyle);
                if (Button(new Rect(954, 596, 130, 38), "목록으로", Mint)) albumSelected = null;
                return;
            }
            if (albumPhotos.Length == 0)
            {
                Label(196, 160, 888, 60, "아직 찍은 사진이 없어요. 탐험하다가 F2를 눌러 사진을 찍어 보세요.", textStyle);
                return;
            }
            int start = albumPage * AlbumPageSize;
            for (int i = 0; i < AlbumPageSize && start + i < albumPhotos.Length; i++)
            {
                string path = albumPhotos[start + i];
                Rect cell = new(196 + i % 3 * 304, 146 + i / 3 * 208, 280, 158);
                Fill(new Rect(cell.x - 4, cell.y - 4, cell.width + 8, cell.height + 8), Color.white);
                GUI.DrawTexture(cell, AlbumTexture(path), ScaleMode.ScaleAndCrop);
                if (pointerUp && cell.Contains(pointer)) { albumSelected = path; pointerUp = false; }
            }
            int pages = (albumPhotos.Length - 1) / AlbumPageSize + 1;
            GUI.enabled = albumPage > 0;
            if (Button(new Rect(196, 596, 130, 38), "◀ 이전", C("#EADBC6"))) albumPage--;
            GUI.enabled = albumPage < pages - 1;
            if (Button(new Rect(954, 596, 130, 38), "다음 ▶", C("#EADBC6"))) albumPage++;
            GUI.enabled = true;
            Label(340, 600, 600, 32, $"{albumPage + 1} / {pages}   ·   사진 {albumPhotos.Length}장   ·   사진을 누르면 크게 볼 수 있어요", smallStyle);
        }
    }
}
