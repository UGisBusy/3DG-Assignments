using UnityEngine;

namespace Mini3
{
    // Floating name above a zone. Always turns to face the camera and bobs gently.
    public class ZoneLabel : MonoBehaviour
    {
        public float bobHeight = 0.15f;
        public float bobSpeed = 2f;

        Vector3 basePosition;
        Transform cam;

        void Start()
        {
            basePosition = transform.localPosition;
            if (Camera.main != null) cam = Camera.main.transform;
        }

        void LateUpdate()
        {
            transform.localPosition = basePosition + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);
            // text is readable when its forward axis points away from the camera
            if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.position);
        }
    }
}
