using UnityEngine;

namespace FactoryEscape.Player
{
    // 점프스케어 모델 프리팹에 붙여 프로필 값으로는 못 만드는 움직임(머리카락 촉수 등)을 더하는 부품.
    // DeathJumpscarePresenter가 연출 시간에 맞춰 매 프레임 부른다.
    public interface IJumpscareMotion
    {
        // 카메라 위치에 더할 흔들림(카메라 기준 축, m). 붙잡혀 버둥대는 느낌 등에 쓴다.
        Vector3 ViewOffset(float time);

        // 카메라와 괴물 자세가 정해진 뒤 부른다.
        void Apply(float time, Camera camera);
    }

    public interface IJumpscareShot
    {
        void Frame(Camera camera, Vector3 eye, Quaternion view, Transform previousHead);

        float BackgroundVolume(float time);

        // Updates the shot and returns its black overlay opacity.
        float Apply(float time, Camera camera);
    }
}
