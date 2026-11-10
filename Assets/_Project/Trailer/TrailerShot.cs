using FactoryEscape.Escape;
using UnityEngine;
using UnityEngine.Playables;

namespace FactoryEscape.Trailer
{
    // 트레일러 컷 하나. 카메라·소품·Timeline을 이 오브젝트 아래에 두고, 꺼진 채로 둔다.
    // TrailerLauncher가 맵이 다 만들어진 뒤 Begin을 불러 켜고 Timeline을 재생한다.
    public sealed class TrailerShot : MonoBehaviour
    {
        [SerializeField]
        private PlayableDirector _director;

        // 켜면 시작 엘리베이터 문이 열리는 순간 재생한다. 그 전까지는 첫 프레임 자세로 기다린다.
        [SerializeField]
        private bool _startOnEntryDoor;

        public void Begin()
        {
            gameObject.SetActive(true);
            _director.Evaluate();
            if (_startOnEntryDoor)
            {
                ElevatorEntrySequence.EntryDoorOpened += Play;
            }
            else
            {
                Play();
            }
        }

        private void Play()
        {
            ElevatorEntrySequence.EntryDoorOpened -= Play;
            _director.Play();
        }

        private void OnDestroy()
        {
            ElevatorEntrySequence.EntryDoorOpened -= Play;
        }
    }
}
