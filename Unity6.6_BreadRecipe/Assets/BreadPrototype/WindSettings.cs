using UnityEngine;

namespace BreadPrototype
{
    // The village wind that sways trees, grass and flowers (materials on the BreadPrototype/WindLit shader,
    // Assets/ART/Wind). How far each kind of plant bends is set on its material (Wind Bend / Wind Flutter);
    // this sets the direction, strength and pace for all of them, also while editing the scene.
    [ExecuteAlways]
    public class WindSettings : MonoBehaviour
    {
        [Tooltip("바람이 부는 방향 (위에서 본 각도, 0 = +Z 쪽)")]
        [Range(0f, 360f)] public float direction = 60f;
        [Tooltip("바람 세기 — 0이면 멈춰요")]
        [Range(0f, 3f)] public float strength = 1f;
        [Tooltip("흔들리는 빠르기")]
        [Range(0.1f, 3f)] public float speed = 1f;

        private static readonly int WindId = Shader.PropertyToID("_BreadWind");
        private static readonly int SpeedId = Shader.PropertyToID("_BreadWindSpeed");

        private void OnEnable() => Apply();
        private void OnValidate() => Apply();
        private void Update() => Apply();

        private void OnDisable() => Shader.SetGlobalVector(WindId, Vector4.zero);

        private void Apply()
        {
            Vector3 dir = Quaternion.Euler(0, direction, 0) * Vector3.forward;
            Shader.SetGlobalVector(WindId, new Vector4(dir.x, 0, dir.z, strength));
            Shader.SetGlobalFloat(SpeedId, speed);
        }
    }
}
