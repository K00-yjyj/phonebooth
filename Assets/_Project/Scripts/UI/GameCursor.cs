using UnityEngine;

namespace FactoryEscape.UI
{
    public static class GameCursor
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            Cursor.SetCursor(
                Resources.Load<Texture2D>("Frontend/BlackCursor"),
                new Vector2(16f, 2f),
                CursorMode.Auto
            );
        }
    }
}
