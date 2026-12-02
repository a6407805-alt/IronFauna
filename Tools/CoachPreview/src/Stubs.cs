using System.Collections.Generic;
namespace IronFauna.Boxing { public class MechBoxer { public float damageScale = 1, maxSpeed = 1, sprintSpeed = 1, staminaMax = 1, stamina, staminaRegen = 1, guardCostScale = 1; } }
namespace IronFauna.Brawl { public class MechRagdoll { public float maxHealth = 100, health, poiseMax = 50; public IronFauna.Boxing.MechBoxer ghost; public void ScaleLimbHealth(float f) { } } }
namespace IronFauna.Pilots
{
    public class PilotProfile
    {
        public int scrap, xp, coachSuit, coachSkin, coachAccent, coachBody, coachHairStyle, coachHairColor;
        public List<string> coachOwned = new List<string>();
        public string[] coachWear = new string[CoachWardrobe.SlotCount];
        public int Level => 10;
    }
    public static class PilotStore { public static void Save() { } }
}
