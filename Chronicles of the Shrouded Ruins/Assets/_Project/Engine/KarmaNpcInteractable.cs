using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// 3D NPC interactable (Shi Hao, Ye Fan, Chu Feng) that triggers Karma dialogue when player presses G nearby.
    /// </summary>
    public sealed class KarmaNpcInteractable : MonoBehaviour
    {
        [SerializeField] private string npcId = "npc_shihao";
        [SerializeField] private string npcDisplayName = "少年石昊";
        [SerializeField] private string promptText = "石村之外大荒凶險，道友欲往何處？";
        [SerializeField] private float interactRadius = 3.5f;
        [SerializeField] private KarmaEventSO karmaEvent;

        private Transform _playerTransform;

        private void Start()
        {
            EnsureDefaultEvent();
            var streamer = FindFirstObjectByType<WorldSceneStreamer>();
            streamer?.RegisterKarmaEvent(karmaEvent);

            var actors = FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
            for (int i = 0; i < actors.Length; i++)
            {
                if (actors[i].IsPlayer)
                {
                    _playerTransform = actors[i].transform;
                    break;
                }
            }
        }

        private void Update()
        {
            if (_playerTransform == null || Keyboard.current == null) return;

            if (Keyboard.current.gKey.wasPressedThisFrame)
            {
                float dist = Vector3.Distance(transform.position, _playerTransform.position);
                if (dist <= interactRadius)
                {
                    OpenDialogue();
                }
            }
        }

        public void ConfigureNpc(string id, string displayName, string prompt)
        {
            npcId = id;
            npcDisplayName = displayName;
            promptText = prompt;
        }

        private void OpenDialogue()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null || karmaEvent == null) return;

            var choices = new string[karmaEvent.Choices.Count];
            for (int i = 0; i < karmaEvent.Choices.Count; i++)
            {
                choices[i] = karmaEvent.Choices[i].ChoiceText;
            }

            ctx.Bus.Publish(new KarmaDialogueOpenedEvent
            {
                EventId = karmaEvent.Id,
                NpcId = npcId,
                NpcDisplayName = npcDisplayName,
                PromptText = promptText,
                ChoiceTexts = choices
            });
        }

        private void EnsureDefaultEvent()
        {
            if (karmaEvent != null) return;

            karmaEvent = ScriptableObject.CreateInstance<KarmaEventSO>();
            karmaEvent.InitializeIdentity($"karma_{npcId}", npcDisplayName);
            string json = JsonUtility.ToJson(new KarmaEventSOHelper
            {
                npcId = npcId,
                choices = new List<KarmaChoice>
                {
                    new KarmaChoice { ChoiceText = "贈予獸奶／源石結善緣", AffinityDelta = 25, GrantedKarmaFlag = $"ally_{npcId}" },
                    new KarmaChoice { ChoiceText = "切磋論道", AffinityDelta = 10, GrantedKarmaFlag = $"spar_{npcId}" },
                    new KarmaChoice { ChoiceText = "冷眼旁觀／奪寶", AffinityDelta = -30, GrantedKarmaFlag = $"enemy_{npcId}" }
                }
            });
            JsonUtility.FromJsonOverwrite(json, karmaEvent);
        }

        [System.Serializable]
        private class KarmaEventSOHelper
        {
            public string npcId;
            public List<KarmaChoice> choices;
        }
    }
}
