using UnityEngine;

namespace MyGame.AI
{
    /// <summary>
    /// Acts as the overseer for the pacing and global state of the stalker system.
    /// Updates shared blackboards with information like player stress, global spawn points, etc.
    /// Does not control enemies directly, but influences their utility scoring via the blackboard.
    /// </summary>
    public class DirectorAI : MonoBehaviour
    {
        [Tooltip("The global blackboard shared among all AI.")]
        public EnemyBlackboard globalBlackboard;

        [Header("Tension Variables")]
        [Tooltip("Overall tension driving the pacing from 0-100.")]
        [Range(0f, 100f)]
        public float tension = 0f;
        public float playerStress = 0f;
        public float timeSinceSafety = 0f;
        public int recentChases = 0;

        [Header("Director Tuning")]
        public float stressDecayRate = 2f;
        public float ambientTensionIncreaseRate = 1f;
        [Tooltip("Max tension before forcing a breather state.")]
        public float peakTensionThreshold = 95f;

        private Transform playerTransform;

        private enum TensionPhase
        {
            Low,        // Distant sounds, brief appearances
            Medium,     // Nearby movement, visual sightings
            High,       // Stalking events
            Breather    // Temporarily reduce pressure aggressively (Extreme tension hit)
        }

        private TensionPhase currentPhase = TensionPhase.Low;
        private string lastEventFired = "";
        private float eventCooldown = 0f;

        private void Start()
        {
            if (globalBlackboard == null)
            {
                globalBlackboard = gameObject.AddComponent<EnemyBlackboard>();
            }

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                playerTransform = player.transform;
            }
        }

        private void Update()
        {
            UpdateGlobalKnowledge();
            ManageTension();
            EvaluateEvents();
        }

        private void UpdateGlobalKnowledge()
        {
            if (playerTransform != null)
            {
                globalBlackboard.SetData("PlayerPosition", playerTransform.position);
            }

            // Sync pacing variables to global blackboard for enemies to read
            globalBlackboard.SetData("Tension", tension);
            globalBlackboard.SetData("PlayerStress", playerStress);
        }

        private void ManageTension()
        {
            if (eventCooldown > 0f)
            {
                eventCooldown -= Time.deltaTime;
            }

            // Accumulate base tension/stress over time
            timeSinceSafety += Time.deltaTime;

            if (currentPhase != TensionPhase.Breather)
            {
                // Naturally escalate tension
                tension += ambientTensionIncreaseRate * Time.deltaTime;
                playerStress -= stressDecayRate * Time.deltaTime; // Stress decays naturally unless provoked
            }
            else
            {
                // Breather phase: aggressively drop tension to give the player a rest
                tension -= (ambientTensionIncreaseRate * 5f) * Time.deltaTime;
                playerStress -= (stressDecayRate * 2f) * Time.deltaTime;

                if (tension <= 20f)
                {
                    currentPhase = TensionPhase.Low;
                    timeSinceSafety = 0f;
                }
            }

            tension = Mathf.Clamp(tension, 0f, 100f);
            playerStress = Mathf.Clamp(playerStress, 0f, 100f);

            // Determine Phase logic
            if (tension >= peakTensionThreshold)
            {
                currentPhase = TensionPhase.Breather;
            }
            else if (currentPhase != TensionPhase.Breather)
            {
                if (tension < 40f) currentPhase = TensionPhase.Low;
                else if (tension < 75f) currentPhase = TensionPhase.Medium;
                else currentPhase = TensionPhase.High;
            }
        }

        /// <summary>
        /// Fires weighted stochastic events based on the current tension phase.
        /// Avoids firing the exact same event type twice in a row.
        /// </summary>
        private void EvaluateEvents()
        {
            if (eventCooldown > 0f) return;

            string selectedEvent = "";

            switch (currentPhase)
            {
                case TensionPhase.Low:
                    selectedEvent = GetWeightedRandomEvent(new[] { "DistantSound", "AmbientCreak", "BriefShadow" }, new[] { 50, 30, 20 });
                    eventCooldown = Random.Range(10f, 25f);
                    break;
                case TensionPhase.Medium:
                    selectedEvent = GetWeightedRandomEvent(new[] { "NearbyMovement", "LightFlicker", "VisualSighting" }, new[] { 40, 40, 20 });
                    eventCooldown = Random.Range(7f, 15f);
                    break;
                case TensionPhase.High:
                    selectedEvent = GetWeightedRandomEvent(new[] { "StalkEvent", "FakeCharge", "WhisperBehind" }, new[] { 60, 20, 20 });
                    eventCooldown = Random.Range(4f, 10f);
                    break;
                case TensionPhase.Breather:
                    // During breather, almost no events fire.
                    break;
            }

            if (!string.IsNullOrEmpty(selectedEvent))
            {
                FireEvent(selectedEvent);
            }
        }

        private string GetWeightedRandomEvent(string[] events, int[] weights)
        {
            int totalWeight = 0;
            for (int i = 0; i < events.Length; i++)
            {
                // Soft penalty: If this was the last event, heavily reduce its chance to avoid repeating
                int effectiveWeight = events[i] == lastEventFired ? weights[i] / 4 : weights[i];
                totalWeight += effectiveWeight;
            }

            int randomVal = Random.Range(0, totalWeight);
            int currentSum = 0;

            for (int i = 0; i < events.Length; i++)
            {
                int effectiveWeight = events[i] == lastEventFired ? weights[i] / 4 : weights[i];
                currentSum += effectiveWeight;

                if (randomVal <= currentSum)
                {
                    lastEventFired = events[i];
                    return events[i];
                }
            }

            return events[0];
        }

        private void FireEvent(string eventName)
        {
            Debug.Log($"[Director AI] Triggering Event: {eventName} | Phase: {currentPhase}");

            // Add slight bump to stress on event trigger
            playerStress += Random.Range(5f, 15f);

            // Here you would hook into custom manager systems. For example:
            if (eventName == "DistantSound" || eventName == "AmbientCreak" || eventName == "NearbyMovement")
            {
                // Play a generic sound via noise manager
                if (playerTransform != null)
                {
                    Vector3 noiseOffset = Random.onUnitSphere * (currentPhase == TensionPhase.Low ? 30f : 15f);
                    noiseOffset.y = 0;
                    if (NoiseManager.Instance != null)
                    {
                        NoiseManager.Instance.EmitNoise(playerTransform.position + noiseOffset, 0.5f);
                    }
                    else
                    {
                        Debug.LogWarning("[Director AI] NoiseManager instance not available when firing event.");
                    }
                }
            }

            // Note: Stalk Events will naturally bubble down to enemies reading blackboard.Tension > 75
        }

        public void ReportPlayerChased()
        {
            recentChases++;
            tension += 25f;
            playerStress += 40f;
            timeSinceSafety = 0f;
        }
    }
}