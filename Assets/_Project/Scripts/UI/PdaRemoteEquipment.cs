using System.Collections.Generic;
using FactoryEscape.Exploration;
using FactoryEscape.Monster;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.UI
{
    // Only the equipment pose is public. Each player's map stays in their owner-only UI.
    public sealed class PdaRemoteEquipment : MonoBehaviour
    {
        private readonly Dictionary<ulong, PdaRemotePose> _models = new();
        private readonly List<ulong> _missing = new();
        private PdaHandheld _prefab;
        private float _nextScan;

        public void Bind(PdaHandheld prefab)
        {
            _prefab = prefab;
        }

        private void Update()
        {
            var network = NetworkManager.Singleton;
            if (network == null || !network.IsListening || _prefab == null)
            {
                ClearModels();
                return;
            }

            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 0.25f;
                AttachModels(network);
            }

            foreach (var pair in _models)
            {
                var model = pair.Value;
                if (model == null)
                {
                    continue;
                }
                var exploration = model.GetComponentInParent<PlayerExploration>();
                var target = exploration != null ? exploration.GetComponent<MonsterTarget>() : null;
                bool alive =
                    exploration != null
                    && exploration.IsSpawned
                    && (target == null || target.IsAlive);
                if (alive)
                {
                    model.SetRaised(exploration.IsPdaRaised);
                }
                else
                {
                    model.HideImmediately();
                }
            }
        }

        private void AttachModels(NetworkManager network)
        {
            _missing.Clear();
            foreach (var pair in _models)
            {
                if (pair.Value == null)
                {
                    _missing.Add(pair.Key);
                }
            }
            foreach (ulong id in _missing)
            {
                _models.Remove(id);
            }

            foreach (var player in network.SpawnManager.SpawnedObjectsList)
            {
                if (
                    !player.IsPlayerObject
                    || player.IsOwner
                    || _models.ContainsKey(player.OwnerClientId)
                    || player.GetComponent<PlayerExploration>() == null
                )
                {
                    continue;
                }

                var anchor = FindAnchor(player.transform);
                var model = Instantiate(_prefab, anchor);
                model.name = "RemotePDA";
                model.enabled = false;
                Vector3 anchorScale = anchor.lossyScale;
                model.transform.localScale = new Vector3(
                    0.6f / Mathf.Max(Mathf.Abs(anchorScale.x), 0.0001f),
                    0.6f / Mathf.Max(Mathf.Abs(anchorScale.y), 0.0001f),
                    0.6f / Mathf.Max(Mathf.Abs(anchorScale.z), 0.0001f)
                );
                foreach (var child in model.GetComponentsInChildren<Transform>(true))
                {
                    child.gameObject.layer = 0;
                }
                AddScreen(model);
                var pose = model.gameObject.AddComponent<PdaRemotePose>();
                pose.Bind(anchor == player.transform);
                _models.Add(player.OwnerClientId, pose);
            }
        }

        private static Transform FindAnchor(Transform player)
        {
            foreach (var child in player.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "PdaSocket")
                {
                    return child;
                }
            }
            return player;
        }

        private static void AddScreen(PdaHandheld model)
        {
            if (model.RemoteScreenMaterial == null)
            {
                return;
            }
            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "RemoteScreen";
            Destroy(screen.GetComponent<Collider>());
            screen.transform.SetParent(model.ScreenMount, false);
            screen.transform.localPosition = Vector3.zero;
            screen.transform.localScale = new Vector3(model.ScreenSize.x, model.ScreenSize.y, 1f);
            screen.GetComponent<Renderer>().sharedMaterial = model.RemoteScreenMaterial;
        }

        private void OnDestroy()
        {
            ClearModels();
        }

        private void ClearModels()
        {
            foreach (var model in _models.Values)
            {
                if (model != null)
                {
                    Destroy(model.gameObject);
                }
            }
            _models.Clear();
        }
    }
}
