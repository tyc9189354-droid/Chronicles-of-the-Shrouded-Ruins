using System;

namespace ShroudedRuins.Core
{
    /// <summary>
    /// Unified clock service separating pausable CombatTime from WorldLifespan progression.
    /// Systems must never call UnityEngine.Time.deltaTime directly.
    /// </summary>
    public sealed class GameClock
    {
        public bool IsCombatPaused { get; private set; }
        public float CombatTimeScale { get; private set; } = 1f;
        public float CombatDeltaTime { get; private set; }
        public double CombatElapsed { get; private set; }

        public float YearsPerRealSecond { get; set; } = 0.01f;
        public double WorldLifespanElapsedYears { get; private set; }

        public void SetCombatPaused(bool paused)
        {
            IsCombatPaused = paused;
            if (paused) CombatDeltaTime = 0f;
        }

        public void SetCombatTimeScale(float scale)
        {
            CombatTimeScale = Math.Max(0f, scale);
        }

        public void Tick(float rawDeltaTime)
        {
            if (rawDeltaTime < 0f) rawDeltaTime = 0f;

            if (IsCombatPaused)
            {
                CombatDeltaTime = 0f;
            }
            else
            {
                CombatDeltaTime = rawDeltaTime * CombatTimeScale;
                CombatElapsed += CombatDeltaTime;
            }

            WorldLifespanElapsedYears += rawDeltaTime * YearsPerRealSecond;
        }

        public void Reset()
        {
            IsCombatPaused = false;
            CombatTimeScale = 1f;
            CombatDeltaTime = 0f;
            CombatElapsed = 0d;
            WorldLifespanElapsedYears = 0d;
        }
    }
}
