using ShroudedRuins.Core;
using UnityEngine;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// Scene-level runtime host for Core services (GameClock, EventBus, GameStateStore).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameRuntimeContext : MonoBehaviour
    {
        public static GameRuntimeContext Instance { get; private set; }

        public GameClock Clock { get; private set; }
        public EventBus Bus { get; private set; }
        public GameStateStore StateStore { get; private set; }

        private int _nextEntityId = 1;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Clock = new GameClock();
            Bus = new EventBus();
            StateStore = new GameStateStore();
        }

        private void Update()
        {
            Clock.Tick(Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public EntityId AllocateEntityId()
        {
            return new EntityId(_nextEntityId++);
        }
    }
}
