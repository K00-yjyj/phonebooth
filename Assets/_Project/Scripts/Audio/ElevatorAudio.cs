using UnityEngine;

namespace FactoryEscape.Audio
{
    // 엘리베이터 문·운행 소리. 엘리베이터 동작은 모든 피어에서 같은 순서로 실행되므로 소리도 각자 낸다.
    // 괴물이 듣는 엘리베이터 소음은 ElevatorShaft가 NoiseEvents로 따로 낸다.
    [RequireComponent(typeof(AudioSource))]
    public sealed class ElevatorAudio : MonoBehaviour
    {
        [SerializeField]
        private AudioClip _doorOpen;

        [SerializeField]
        private AudioClip _doorClose;

        [SerializeField]
        private AudioClip _rideStart;

        [SerializeField]
        private AudioClip _rideLoop;

        [SerializeField]
        private AudioClip _rideEnd;

        [SerializeField]
        private float _doorVolume = 0.6f;

        private AudioSource _source;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
        }

        public void PlayDoorOpen()
        {
            _source.PlayOneShot(_doorOpen, _doorVolume);
        }

        public void PlayDoorClose()
        {
            _source.PlayOneShot(_doorClose, _doorVolume);
        }

        public void StartRide()
        {
            _source.PlayOneShot(_rideStart);
            _source.clip = _rideLoop;
            _source.loop = true;
            _source.Play();
        }

        // 층 이동은 탄 사람을 도착 층 칸으로 옮기므로, 운행 소리는 출발 칸에서 멈추고 도착 소리는 도착 칸에서 낸다.
        public void StopRide()
        {
            _source.Stop();
        }

        public void PlayArrival()
        {
            _source.PlayOneShot(_rideEnd);
        }
    }
}
