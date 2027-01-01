using UnityEngine;
using System.Collections.Generic;

namespace MyGame.World
{
    [RequireComponent(typeof(Collider))]
    public class WaterInteractionTrigger : MonoBehaviour
    {
        [Header("Impact Ripple Settings")]
        public float impactStrengthMultiplier = 1.0f;
        public float minImpactVelocity = 0.1f; // lowered so walking triggers it

        [Header("Continuous Ripple Settings")]
        public float minSpeedToRipple = 0.3f;  // minimum movement speed
        public float rippleIntervalFast = 0.1f; // seconds between ripples when running
        public float rippleIntervalSlow = 0.4f; // seconds between ripples when walking

        private Dictionary<int, float> _lastSpawnTime = new Dictionary<int, float>();

        void OnTriggerEnter(Collider other)
        {
            // Spawn one strong ripple on entry
            Vector3 spawnPos = other.ClosestPoint(transform.position);
            spawnPos.y = transform.position.y;

            RippleManager.Instance?.SpawnRipple(
                spawnPos,
                strength: 1.0f * impactStrengthMultiplier
            );

            _lastSpawnTime[other.GetInstanceID()] = Time.time;
        }

        void OnTriggerStay(Collider other)
        {
            int id = other.GetInstanceID();

            // Get movement speed
            float speed = 0f;
            Rigidbody rb = other.attachedRigidbody;
            CharacterController cc = other.GetComponent<CharacterController>();

            if (rb != null)
            {
                speed = new Vector2(rb.linearVelocity.x, rb.linearVelocity.z).magnitude;
            }
            else if (cc != null)
            {
                speed = new Vector2(cc.velocity.x, cc.velocity.z).magnitude;
            }

            // Skip if not moving enough
            if (speed < minSpeedToRipple) return;

            // Calculate interval based on speed
            float interval = Mathf.Lerp(rippleIntervalSlow, rippleIntervalFast, speed / 8f);

            // Check cooldown
            if (_lastSpawnTime.TryGetValue(id, out float last))
            {
                if (Time.time - last < interval) return;
            }

            _lastSpawnTime[id] = Time.time;

            // Spawn position at object's feet on water surface
            Vector3 spawnPos = other.ClosestPoint(transform.position);
            spawnPos.y = transform.position.y;

            // Stronger ripple at higher speed
            float strength = Mathf.Lerp(0.3f, 1.0f, speed / 8f) * impactStrengthMultiplier;

            RippleManager.Instance?.SpawnRipple(spawnPos, strength: strength);
        }

        void OnTriggerExit(Collider other)
        {
            _lastSpawnTime.Remove(other.GetInstanceID());
        }
    }
}
