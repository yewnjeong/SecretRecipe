using UnityEngine;

namespace BreadPrototype
{
    // A picture of what lies past a door — the shop inside, or the village outside — lying flat against the
    // door's face and shown in play only while that door stands open, so it fills the doorway as the door moves
    // even where a solid wall sits behind it. Shop doors, the 그믐화덕 bookshelf and the 비밀정원 tower window
    // all have one. Made (and remade) by the menu BreadPrototype/문 너머 이미지 굽기.
    // Editing in the scene: BreadPrototype/문 너머 이미지 · 씬에서 보기 shows them all; move, resize or rotate
    // freely, and drop your own picture into "Picture" with "Keep Picture" on so a rebake won't replace it.
    // The picture is a daytime shot, so in play it takes on the current ambient light to dim and cool at night.
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public class DoorView : MonoBehaviour
    {
        [Tooltip("What shows through the doorway.")]
        public Texture2D picture;
        [Tooltip("On: 문 너머 이미지 굽기 leaves this picture alone (for a picture you put in yourself).")]
        public bool keepPicture;
        [Tooltip("The moving part of the door (leaf, bookshelf panel, window); the picture shows while it is moved.")]
        [SerializeField] private Transform leaf;
        [Tooltip("Ambient light the picture was taken in; brighter ambient leaves it as shot.")]
        [SerializeField] private Color shotAmbient = new(0.714f, 0.663f, 0.678f);
        [Tooltip("How much brighter the picture gets as the door swings fully open (light spilling through; blooms).")]
        [SerializeField] private float glow = .6f;
        [Tooltip("How far the door part moves when fully open (degrees, or metres for a sliding part).")]
        [SerializeField] private float fullOpen = 80;

        private Renderer shown;
        private MaterialPropertyBlock block;
        private Quaternion closedRotation;
        private Vector3 closedPosition;
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColor = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            shown = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
            if (leaf != null) { closedRotation = leaf.localRotation; closedPosition = leaf.localPosition; }
        }

        private void OnValidate() => Paint(Color.white);

        private void LateUpdate()
        {
            if (!Application.isPlaying) { Paint(Color.white); return; }
            float angle = leaf == null ? fullOpen : Quaternion.Angle(leaf.localRotation, closedRotation);
            float slide = leaf == null ? 0 : (leaf.localPosition - closedPosition).magnitude;
            shown.enabled = angle > 1.5f || slide > .03f;
            if (!shown.enabled) return;
            float open = Mathf.Clamp01(Mathf.Max(angle / Mathf.Max(fullOpen, 1), slide));
            Color ambient = RenderSettings.ambientLight;
            float light = 1 + glow * open;
            Paint(new Color(Ratio(ambient.r, shotAmbient.r) * light, Ratio(ambient.g, shotAmbient.g) * light, Ratio(ambient.b, shotAmbient.b) * light, 1));
        }

        private void Paint(Color tint)
        {
            if (shown == null) shown = GetComponent<Renderer>();
            block ??= new MaterialPropertyBlock();
            shown.GetPropertyBlock(block);
            if (picture != null) block.SetTexture(BaseMap, picture);
            block.SetColor(BaseColor, tint);
            shown.SetPropertyBlock(block);
        }

        private static float Ratio(float now, float shot) => Mathf.Clamp01(now / Mathf.Max(shot, .01f));
    }
}
