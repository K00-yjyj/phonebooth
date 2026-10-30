using TMPro;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Missions.Editor
{
    public static partial class CoreMissionArtBuilder
    {
        private static void ReferenceRepairArt()
        {
            ReferenceServices("repair");
            HousingBox("Repair cabinet", V(-.17f, 1.37f, .20f), V(1.31f, 1.13f, .25f), _olive);
            Box("Open maintenance recess", V(.02f, 1.37f, .335f), V(.85f, 1.01f, .025f), _rubber);
            Box("Internal mounting plate", V(.02f, 1.37f, .353f), V(.78f, .95f, .018f), _pedestal);
            ReferenceFrame(
                "Service opening lip",
                V(.02f, 1.37f, .385f),
                new Vector2(.84f, 1.00f),
                .025f,
                _steel
            );
            Corners(V(.02f, 1.37f, .405f), .72f, .88f);
            Plate("MAINTENANCE", V(-.04f, 2.02f, .23f), .80f, .12f);
            Rod(
                "Inspection lamp glass",
                V(.02f, 1.76f, .46f),
                V(.23f, 1.76f, .46f),
                .085f,
                _workLamp
            );
            foreach (float x in new[] { .015f, .08f, .16f, .235f })
            {
                var ring = Assembly(
                    "Lamp cage hoop",
                    V(x, 1.76f, .46f),
                    () => Ring("Guard hoop", Vector3.zero, .105f, _rust)
                );
                ring.localRotation = Quaternion.Euler(0, 90, 0);
            }
            foreach (float y in new[] { -.04f, .04f })
            {
                Rod(
                    "Lamp cage rail",
                    V(-.015f, 1.76f + y, .50f),
                    V(.265f, 1.76f + y, .50f),
                    .008f,
                    _rust
                );
            }
            InspectionLight(V(.13f, 1.67f, .57f), .12f);
            for (int i = 0; i < 3; i++)
            {
                float x = .27f - i * .23f;
                Box("Fuse holder", V(x, 1.37f, .405f), V(.18f, .47f, .065f), _rust);
                Rod("Ceramic fuse", V(x, 1.22f, .47f), V(x, 1.52f, .47f), .106f, _ceramic);
                foreach (float y in new[] { 1.18f, 1.56f })
                {
                    Rod(
                        "Fuse contact",
                        V(x, y - .045f, .47f),
                        V(x, y + .045f, .47f),
                        .133f,
                        _steel
                    );
                    Screw(V(x, y, .545f));
                }
                Cable(
                    "Fuse service cable",
                    V(x, 1.13f, .47f),
                    V(-.31f, 1.04f + i * .02f, .44f),
                    i == 0 ? _redPaint : _rubber,
                    .13f,
                    .027f
                );
                Assembly(
                    "Feedback moving repair core " + i,
                    V(x, 1.22f, .479f),
                    () => Rod("Green charge", Vector3.zero, V(0, .30f, 0), .109f, _green)
                );
            }
            Box("Terminal rail", V(-.34f, 1.39f, .43f), V(.075f, .39f, .07f), _ceramic);
            for (int i = 0; i < 4; i++)
            {
                Screw(V(-.34f, 1.27f + i * .078f, .48f));
            }
            var door = Assembly(
                "Open hinged service door",
                V(.48f, 1.37f, .33f),
                () =>
                {
                    Box("Door folded rim", V(.37f, 0, 0), V(.77f, 1.12f, .065f), _steel);
                    Box("Door enamel face", V(.37f, 0, .043f), V(.70f, 1.05f, .025f), _olive);
                    Corners(V(.37f, 0, .062f), .62f, .96f);
                    Vents(V(.37f, -.36f, .064f), 3, .31f);
                    Rod("Door latch", V(.68f, -.08f, .09f), V(.68f, .08f, .09f), .031f, _steel);
                    Vector3[] points =
                    {
                        V(.37f, .22f, .065f),
                        V(.22f, -.06f, .065f),
                        V(.52f, -.06f, .065f),
                        V(.37f, .22f, .065f),
                    };
                    for (int i = 1; i < points.Length; i++)
                    {
                        Rod(
                            "Electrical warning triangle",
                            points[i - 1],
                            points[i],
                            .009f,
                            _yellowPaint
                        );
                    }
                    Rod(
                        "Warning lightning upper",
                        V(.34f, .13f, .078f),
                        V(.40f, .055f, .078f),
                        .018f,
                        _yellowPaint
                    );
                    Rod(
                        "Warning lightning lower",
                        V(.40f, .055f, .078f),
                        V(.35f, -.015f, .078f),
                        .018f,
                        _yellowPaint
                    );
                    var collider = new GameObject(
                        "Service door collision"
                    ).AddComponent<BoxCollider>();
                    collider.transform.SetParent(_root, false);
                    collider.center = V(.37f, 0, 0);
                    collider.size = V(.77f, 1.12f, .065f);
                }
            );
            door.localRotation = Quaternion.Euler(0, -38f, 0);
            foreach (float y in new[] { .99f, 1.73f })
            {
                Rod(
                    "Door hinge",
                    V(.47f, y - .065f, .36f),
                    V(.47f, y + .065f, .36f),
                    .043f,
                    _steel
                );
            }
            Box("Progress readout housing", V(-.64f, 1.66f, .35f), V(.33f, .31f, .065f), _rust);
            Box("Progress black glass", V(-.64f, 1.69f, .395f), V(.27f, .18f, .015f), _rubber);
            FeedbackText("0%", V(-.64f, 1.69f, .412f), .25f, .13f, new Color(1f, .10f, .015f));
            Disk("Status lamp", V(-.78f, 1.90f, .355f), .025f, .015f, _amber);
            Box("Repair progress glass", V(-.64f, 1.565f, .395f), V(.27f, .045f, .018f), _rubber);
            Box("Repair instruction plate", V(-.64f, 1.16f, .35f), V(.31f, .43f, .045f), _steel);
            Box(
                "Repair instruction dark face",
                V(-.64f, 1.16f, .38f),
                V(.28f, .39f, .018f),
                _olive
            );
            Corners(V(-.64f, 1.16f, .396f), .23f, .34f);
            Assembly(
                "Wrench pictogram",
                V(-.64f, 1.21f, .40f),
                () =>
                {
                    Rod("Wrench shaft", V(-.055f, -.07f, 0), V(.04f, .055f, 0), .035f, _ivory);
                    Ring("Wrench eye", V(-.065f, -.08f, 0), .055f, _ivory);
                    Rod("Wrench jaw left", V(.04f, .055f, 0), V(.028f, .095f, 0), .025f, _ivory);
                    Rod("Wrench jaw right", V(.04f, .055f, 0), V(.085f, .065f, 0), .025f, _ivory);
                }
            );
            FeedbackText(
                "HOLD TO REPAIR",
                V(-.64f, 1.035f, .40f),
                .25f,
                .043f,
                new Color(.76f, .70f, .54f)
            );
        }

        private static void ReferenceKeypadArt()
        {
            ReferenceServices("keypad");
            HousingBox("Keypad case", V(0, 1.44f, .20f), V(.72f, 1.48f, .25f), _olive);
            Box("Keypad top rain hood", V(0, 2.18f, .30f), V(.82f, .075f, .42f), _olive);
            Box("Keypad left hood cheek", V(.38f, 2.09f, .26f), V(.055f, .20f, .31f), _olive);
            Box("Keypad right hood cheek", V(-.38f, 2.09f, .26f), V(.055f, .20f, .31f), _olive);
            Plate("ACCESS CODE", V(0, 2.02f, .34f), .51f, .082f);
            Box("Code screen bezel", V(0, 1.85f, .35f), V(.53f, .21f, .045f), _steel);
            Box("Code screen glass", V(0, 1.85f, .38f), V(.47f, .15f, .025f), _rubber);
            FeedbackText("____", V(0, 1.85f, .40f), .42f, .13f, new Color(1f, .12f, .02f));
            Disk("Access lamp lens", V(.30f, 1.86f, .355f), .032f, .016f, _amber);
            Corners(V(0, 1.44f, .337f), .63f, 1.35f);
            var cabinetMesh = _beveledBox;
            _beveledBox = SaveMesh("Device rounded keypad cap", BeveledBox(.40f));
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "OK" };
            for (int i = 0; i < keys.Length; i++)
            {
                var p = KeyPosition(i);
                Material rim = i switch
                {
                    9 => _redPaint,
                    11 => _yellowPaint,
                    _ => _rubber,
                };
                Box("Key rim " + keys[i], p, V(.192f, .180f, .055f), rim);
                Box("Key cap " + keys[i], p + V(0, 0, .036f), V(.159f, .148f, .040f), _rubber);
                FeedbackText(keys[i], p + V(0, 0, .063f), .14f, .11f, new Color(.76f, .70f, .54f));
            }
            _beveledBox = cabinetMesh;
        }
    }
}
