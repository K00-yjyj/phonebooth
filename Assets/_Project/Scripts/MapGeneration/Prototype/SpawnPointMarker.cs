using UnityEngine;

namespace PhoneBooth.MapGeneration
{
    public sealed class SpawnPointMarker : MonoBehaviour
    {
        [SerializeField]
        private SpawnPointType _type;

        public SpawnPointType Type => _type;

        public void Configure(SpawnPointType type)
        {
            _type = type;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = GetColor();
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.2f, 0.35f);
        }

        private Color GetColor()
        {
            switch (_type)
            {
                case SpawnPointType.Player:
                    return Color.cyan;
                case SpawnPointType.Telephone:
                    return Color.yellow;
                case SpawnPointType.Item:
                    return Color.green;
                case SpawnPointType.Mission:
                    return Color.magenta;
                case SpawnPointType.Monster:
                    return Color.red;
                case SpawnPointType.MonsterVent:
                    return new Color(1f, 0.5f, 0f);
                default:
                    return Color.white;
            }
        }
    }
}
