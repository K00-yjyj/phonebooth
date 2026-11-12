using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Playables;

namespace FactoryEscape.Trailer
{
    // 트레일러 컷 하나. 카메라·소품·Timeline을 이 오브젝트 아래에 두고, 꺼진 채로 둔다.
    // TrailerLauncher가 맵이 다 만들어진 뒤 Run으로 켜고 Timeline을 끝까지 재생한다.
    public sealed class TrailerShot : MonoBehaviour
    {
        // 시작 엘리베이터 입장 연출이 화면 전체에 그리는 눈 뜨기 화면 이름(ElevatorEntrySequence).
        private const string EntryEyesName = "EntryEyes";

        [SerializeField]
        private PlayableDirector _director;

        // 켜면 시작 엘리베이터 문이 열리는 순간 재생한다. 그 전까지는 첫 프레임 자세로 기다린다.
        // 이미 열려 있으면 바로 재생한다.
        [SerializeField]
        private bool _startOnEntryDoor;

        // 엘리베이터 밖 컷이 입장 연출과 겹칠 때 눈 뜨기 화면이 컷을 가리지 않게 숨긴다.
        [SerializeField]
        private bool _hideEntryEyes;

        // 0보다 크면 Timeline 길이 대신 이만큼(초)만 보여 주고 다음 컷으로 넘어간다.
        [SerializeField, Min(0f)]
        private float _seconds;

        // 0이 아니면 TrailerLauncher의 시드 대신 이 시드로 맵을 만든다. 다른 맵 종류(백룸 등)가 배경인 컷에 쓴다.
        // 맵은 한 번만 만들므로 시드가 다른 컷은 따로 켜서 찍는다.
        [SerializeField, Min(0)]
        private int _seed;

        public int Seed => _seed;

        public IEnumerator Run(Func<bool> entryDoorOpened)
        {
            gameObject.SetActive(true);
            _director.time = 0;
            _director.Evaluate();
            while (_startOnEntryDoor && !entryDoorOpened())
            {
                HideEntryEyes();
                yield return null;
            }

            _director.Play();
            float end = Time.time + (_seconds > 0f ? _seconds : (float)_director.duration);
            while (Time.time < end)
            {
                HideEntryEyes();
                yield return null;
            }
        }

        public void End()
        {
            _director.Stop();
            gameObject.SetActive(false);
        }

        private void HideEntryEyes()
        {
            if (!_hideEntryEyes)
            {
                return;
            }

            var eyes = GameObject.Find(EntryEyesName);
            if (eyes != null)
            {
                eyes.SetActive(false);
            }
        }
    }
}
