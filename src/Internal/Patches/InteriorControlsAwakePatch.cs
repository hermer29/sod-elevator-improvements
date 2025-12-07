using HarmonyLib;

namespace Hermer29.ElevatorImprovements;

[HarmonyPatch(typeof(InteriorControls), "Awake")]
class InteriorControlsAwakePatch
{
	[HarmonyPrefix]
    static void Prefix(InteriorControls __instance)
    {
	    // Triple the acceleration and max speed of an elevator
	    const float maxSpeedOriginal = 3.5f;
	    __instance.defaultStairwell.elevatorMaxSpeed = maxSpeedOriginal * 3;
	    const float originalAcceleration = 0.9f;
	    __instance.defaultStairwell.elevatorAcceleration = originalAcceleration * 3;
    }
}