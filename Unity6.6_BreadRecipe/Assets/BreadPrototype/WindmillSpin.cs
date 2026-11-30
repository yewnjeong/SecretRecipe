using UnityEngine;

namespace BreadPrototype
{
    // Turns a windmill's sails around their axle. Put it on the sail object; its pivot sits on the hub.
    public class WindmillSpin : MonoBehaviour
    {
        [SerializeField] private Vector3 axis = Vector3.forward;
        [SerializeField] private float degreesPerSecond = 30f;

        private void Update()
        {
            transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
