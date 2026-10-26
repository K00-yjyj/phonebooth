using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Testing
{
    // Supplies a known room for the sandbox's two booths without a generated level.
    [RequireComponent(typeof(PdaMapSource))]
    public sealed class PhoneBoothTestMap : MonoBehaviour
    {
        private void Awake()
        {
            GetComponent<PdaMapSource>()
                .UsePreview(
                    new[]
                    {
                        new PdaRoom
                        {
                            Id = "phone-booth-test",
                            Floor = 0,
                            Area = new Rect(-2f, -2f, 7f, 7f),
                            Explored = true,
                            Shared = true,
                        },
                    },
                    System.Array.Empty<PdaDoor>()
                );
        }
    }
}
