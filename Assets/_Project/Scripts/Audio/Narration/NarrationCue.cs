namespace FactoryEscape.Audio.Narration
{
    // 안내 방송이 나오는 상황. 발생 조건은 docs/development/narration.md에 있다.
    // 값은 대본·성우 에셋에 직렬화되므로 순서를 바꾸지 말고 뒤에 추가한다.
    public enum NarrationCue
    {
        RoundStart,
        NextZoneStart,
        MissionProgress,
        EscapeUnlocked,
        WrongInput,
        WorkerLost,
        LastSurvivor,
        EscapeSucceeded,
        EscapeFailed,
        AliveCount,
    }
}
