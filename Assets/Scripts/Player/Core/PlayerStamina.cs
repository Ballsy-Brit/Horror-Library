namespace MyGame.Player
{
    /// <summary>Runtime stamina. The numbers come from a StaminaProfile.</summary>
    public sealed class PlayerStamina
    {
        private readonly StaminaProfile profile;
        private float recoveryTimer;

        public float Current { get; private set; }
        public float Max => profile.maxStamina;
        public bool Depleted { get; private set; }

        public PlayerStamina(StaminaProfile profile)
        {
            this.profile = profile;
            Current = profile.maxStamina;
        }

        /// <summary>Returns true on the frame stamina runs out.</summary>
        public bool Tick(bool sprinting, float deltaTime)
        {
            if (sprinting)
            {
                recoveryTimer = 0f;
                Current -= profile.staminaDrainRate * deltaTime;
                if (Current > 0f) return false;
                Current = 0f;
                bool justEmptied = !Depleted;
                Depleted = true;
                return justEmptied;
            }

            if (Current >= Max)
            {
                recoveryTimer = 0f;
                return false;
            }

            recoveryTimer += deltaTime;
            // After running out, refilling waits for the delay and sprinting waits for a full bar.
            if (Depleted && recoveryTimer < profile.staminaRecoveryDelay) return false;
            Current += profile.staminaRecoveryRate * deltaTime;
            if (Current >= Max)
            {
                Current = Max;
                Depleted = false;
            }
            return false;
        }
    }
}
