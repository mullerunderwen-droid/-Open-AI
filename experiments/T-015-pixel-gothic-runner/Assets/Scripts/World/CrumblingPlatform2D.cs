using System.Collections;
using UnityEngine;

namespace GothicRunner.World
{
    /// <summary>
    /// Platform that jitters for 0.60s when stepped on, collapses for 2.2s, then reforms.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class CrumblingPlatform2D : MonoBehaviour
    {
        public float shakeDuration = 0.60f;
        public float respawnDelay = 2.2f;

        private Collider2D _col;
        private SpriteRenderer _sr;
        private Vector3 _originPos;
        private bool _triggered;

        private void Awake()
        {
            _col = GetComponent<Collider2D>();
            _sr = GetComponent<SpriteRenderer>();
            _originPos = transform.position;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (_triggered || !collision.collider.CompareTag("Player")) return;
            if (collision.collider.transform.position.y >= transform.position.y - 0.1f)
                StartCoroutine(CrumbleRoutine());
        }

        private IEnumerator CrumbleRoutine()
        {
            _triggered = true;
            float t = 0f;
            while (t < shakeDuration)
            {
                t += Time.deltaTime;
                transform.position = _originPos + new Vector3(Mathf.Sin(t * 55f) * 0.06f, 0f, 0f);
                yield return null;
            }
            transform.position = _originPos;
            if (_col != null) _col.enabled = false;
            if (_sr != null)
            {
                var c = _sr.color;
                c.a = 0.18f;
                _sr.color = c;
            }

            yield return new WaitForSeconds(respawnDelay);

            if (_col != null) _col.enabled = true;
            if (_sr != null)
            {
                var c = _sr.color;
                c.a = 1f;
                _sr.color = c;
            }
            _triggered = false;
        }
    }
}
