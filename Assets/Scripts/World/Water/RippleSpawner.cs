using UnityEngine;

namespace MyGame.World
{
    /// <summary>
    /// Convenience static helpers for spawning ripples from any script.
    /// Usage: RippleSpawner.AtPosition(transform.position);
    /// </summary>
    public static class RippleSpawner
    {
        public static void AtPosition(Vector3 pos, float strength = 1f)
            => RippleManager.Instance?.SpawnRipple(pos, strength: strength);

        public static void FromImpact(Vector3 pos, float impactSpeed)
        {
            float s = Mathf.Clamp01(impactSpeed / 10f);
            float r = Mathf.Lerp(1.5f, 6f, s);
            RippleManager.Instance?.SpawnRipple(pos, strength: s, maxRadius: r);
        }

        public static void Rain(Vector3 pos)
            => RippleManager.Instance?.SpawnRipple(pos, strength: 0.2f, maxRadius: 1.5f, expandSpeed: 1.5f);
    }
}
