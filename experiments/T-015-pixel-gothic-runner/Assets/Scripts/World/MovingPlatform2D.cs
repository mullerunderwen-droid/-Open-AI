using UnityEngine;

namespace GothicRunner.World
{
    public class MovingPlatform2D : MonoBehaviour
    {
        public Vector3 pointA;
        public Vector3 pointB;
        public float speed = 2.6f;

        private Rigidbody2D _rb;
        private Vector3 _lastPos;
        private float _t;
        private int _dir = 1;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            if (_rb == null) _rb = gameObject.AddComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.useFullKinematicContacts = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        }

        private void Start()
        {
            if (pointA == Vector3.zero && pointB == Vector3.zero)
            {
                pointA = transform.position;
                pointB = transform.position + new Vector3(4f, 0f, 0f);
            }
            _lastPos = transform.position;
        }

        private void FixedUpdate()
        {
            float dist = Vector3.Distance(pointA, pointB);
            if (dist < 0.05f) return;

            _t += _dir * (speed / dist) * Time.fixedDeltaTime;
            if (_t >= 1f) { _t = 1f; _dir = -1; }
            else if (_t <= 0f) { _t = 0f; _dir = 1; }

            Vector3 next = Vector3.Lerp(pointA, pointB, Mathf.SmoothStep(0f, 1f, _t));
            Vector3 delta = next - _lastPos;
            _rb.MovePosition(next);
            _lastPos = next;

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                var pCol = player.GetComponent<BoxCollider2D>();
                var myCol = GetComponent<BoxCollider2D>();
                if (pCol != null && myCol != null && pCol.bounds.min.y >= myCol.bounds.max.y - 0.30f &&
                    pCol.bounds.max.x >= myCol.bounds.min.x && pCol.bounds.min.x <= myCol.bounds.max.x &&
                    Mathf.Abs(pCol.bounds.min.y - myCol.bounds.max.y) < 0.35f)
                {
                    player.transform.position += delta;
                }
            }
        }
    }
}
