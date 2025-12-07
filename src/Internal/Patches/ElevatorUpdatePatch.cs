using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

using Exception = System.Exception;

namespace Hermer29.ElevatorImprovements;

[HarmonyPatch(typeof(Elevator), "ElevatorUpdate")]
class ElevatorUpdatePatch
{
	private static Dictionary<Elevator, bool> isBeginningToOpenTheDoor = new();

	[HarmonyPrefix]
    static bool Prefix(Elevator __instance, ref bool __runOriginal)
    {
	    __runOriginal = false;
        try
        {
	        if (!isBeginningToOpenTheDoor.ContainsKey(__instance))
		        isBeginningToOpenTheDoor[__instance] = false;
			if (!__instance.inTransit && __instance.calls.Count > 0)
			{
				// Find the latest lift call
				float num = float.PositiveInfinity;
				int key = __instance.currentFloor;
				foreach (Il2CppSystem.Collections.Generic.KeyValuePair<int, Il2CppSystem.Collections.Generic.List<Elevator.ElevatorCall>> keyValuePair in __instance.calls)
				{
					foreach (Elevator.ElevatorCall elevatorCall in keyValuePair.Value)
					{
						if (elevatorCall.registered < num)
						{
							num = elevatorCall.registered;
							key = keyValuePair.Key;
						}
					}
				}
				// If we have not started moving before - start moving
				if (!__instance.inTransit)
				{
					// Lift start delay - removed
					//__instance.liftTimer = __instance.preset.movementDelay;
					__instance.SetInTransit(true);
					// If the door is on the current floor, it exists - closing it
					if (__instance.elevatorFloors != null && __instance.elevatorFloors.ContainsKey(__instance.currentFloor) && __instance.elevatorFloors[__instance.currentFloor].door != null)
					{
						try
						{
							NotifyInteractionForActionWithName(__instance, "Close");
						}
						catch
						{
							Game.Log("Unable to close elevator door!", 2);
						}
					}
				}
				// Determine move direction
				__instance.isGoingUp = false;
				if (key > __instance.currentFloor)
				{
					__instance.isGoingUp = true;
				}
				__instance.UpdateDestination();
			}
		}
		catch
		{
			Game.LogError("Elevator call from idle error!", 2);
		}
		try
		{
			UpdateMovement(__instance);
		}
		catch (Exception ex)
		{
			Game.LogError("Elevator inTransit error: " + ex.ToString(), 2);
		}
		if (__instance.calls != null && __instance.calls.Count <= 0)
		{
			__instance.EndMovement();
		}
		return false;
    }

    private static void UpdateMovement(Elevator __instance)
    {
	    if (!__instance.inTransit)
		    return;
	    
	    UpdateMovementAudio(__instance);

	    float num4 = Mathf.Abs(__instance.desiredY - __instance.spawnedObject.transform.position.y);
	    if (__instance.liftTimer > 0f)
	    {
		    __instance.liftTimer -= Time.deltaTime;
		    __instance.liftTimer = Mathf.Max(__instance.liftTimer, 0f);
	    }
	    else
	    {
		    if (num4 > 0.005f)
		    {
			    WhenMoving(__instance, num4);
		    }
		    // Almost arrived
		    if (num4 is > 0.005f and < 3f && !isBeginningToOpenTheDoor[__instance])
		    {
			    isBeginningToOpenTheDoor[__instance] = true;
			    OpenTheDoorBeforeArrival(__instance);
			    return;
		    }
			if (num4 < 0.005f)
		    {
			    // Arrival
			    __instance.currentSpeed = 0f;
			    __instance.reachedSpeed = 0f;
			    isBeginningToOpenTheDoor[__instance] = false;
		    
			    if (__instance.calls.ContainsKey(__instance.currentFloor))
			    {
				    __instance.calls.Remove(__instance.currentFloor);
				    if (__instance.isMoving)
				    {
					    AudioController.Instance.PlayWorldOneShot(AudioControls.Instance.elevatorDing,
						    Player.Instance, __instance.elevatorFloors[__instance.currentFloor].door.node,
						    __instance.elevatorFloors[__instance.currentFloor].door.controller.transform.position,
						    null, null, 1f, null, false, null, false);
					    __instance.isMoving = false;
				    }

			    

				    if (__instance.calls.Count > 0)
				    {
					    // Trying to remove delay before starting movement
					    // __instance.liftTimer = __instance.preset.liftDelay;
				    }
			    }
			    else
			    {
				    __instance.SetInTransit(false);
			    }
		    }
	    }
    }

    private static bool WhenMoving(Elevator __instance, float num4)
    {
	    __instance.isMoving = true;
	    if (num4 >= __instance.preset.accelerateWhileThisFarAway)
	    {
		    if (__instance.currentSpeed < __instance.preset.elevatorMaxSpeed)
		    {
			    __instance.currentSpeed += __instance.preset.elevatorAcceleration * Time.deltaTime;
			    __instance.currentSpeed = Mathf.Clamp(__instance.currentSpeed, 0f,
				    __instance.preset.elevatorMaxSpeed);
			    __instance.reachedSpeed = __instance.currentSpeed;
		    }
	    }
	    else
	    {
		    __instance.currentSpeed = Mathf.Lerp(__instance.reachedSpeed, 0.15f,
			    1f - num4 / __instance.preset.accelerateWhileThisFarAway);
	    }

	    if (__instance.spawnedObject != null)
	    {
		    __instance.spawnedObject.transform.position = Vector3.MoveTowards(
			    __instance.spawnedObject.transform.position,
			    new Vector3(__instance.spawnedObject.transform.position.x, __instance.desiredY,
				    __instance.spawnedObject.transform.position.z),
			    __instance.currentSpeed * Time.deltaTime);
	    }

	    if (Player.Instance.currentVehicle == __instance.spawnedObject.transform ||
	        Vector3.Distance(Player.Instance.transform.position,
		        __instance.spawnedObject.transform.position) <= 4f)
	    {
		    SessionData.Instance.ExecuteSyncPhysics(SessionData.PhysicsSyncType.onPlayerMovement);
	    }

	    __instance.UpdateCables();
	    Vector3Int v =
		    CityData.Instance.RealPosToPathmapIncludingZ(__instance.spawnedObject.transform.position);
	    int num5 = Mathf.FloorToInt((float)v.z);
	    if (num5 == __instance.currentFloor)
	    {
		    return true;
	    }

	    __instance.currentFloor = num5;
	    var enumerator3 = PathFinder.Instance.tileMap[v].nodes;
	    foreach (var newNode in enumerator3)
	    {
		    if (newNode.room != null)
		    {
			    if (__instance.spawnedObject != null)
			    {
				    __instance.spawnedObject.SetParent(newNode.room.transform, true);
				    break;
			    }

			    break;
		    }
	    }

	    return false;
    }

    private static void OpenTheDoorBeforeArrival(Elevator __instance)
    {
	    // Open doors
	    if (__instance.elevatorFloors != null &&
	        __instance.elevatorFloors.ContainsKey(__instance.currentDestination) &&
	        __instance.elevatorFloors[__instance.currentDestination].door != null)
	    {
		    try
		    {
			    NotifyInteractionForActionWithName(__instance, "Open", __instance.currentDestination);
		    }
		    catch
		    {
			    Game.Log("Unable to open elevator door!", 2);
		    }
	    }
    }

    private static void UpdateMovementAudio(Elevator __instance)
    {
	    if (__instance.movementAudio != null)
	    {
		    UpdateAudioPosition(__instance);
		    if (Player.Instance.currentNode != null && Player.Instance.currentNode.floor != null)
		    {
			    float num2 = Player.Instance.currentNode.position.y +
			                 (float)Player.Instance.currentNode.floor.defaultCeilingHeight * 0.1f -
			                 (float)Player.Instance.currentNode.floorHeight * 0.1f;
			    float y = Player.Instance.currentNode.position.y;
			    float num3 = Mathf.Lerp(y, num2, 0.5f);
			    float y2 = CameraController.Instance.cam.transform.position.y;
			    float value;
			    if (y2 < y || y2 > num2)
			    {
				    value = 1f;
			    }
			    else if (y2 <= num3)
			    {
				    value = 1f - Mathf.InverseLerp(y, num3, y2);
			    }
			    else
			    {
				    value = Mathf.InverseLerp(num3, num2, y2);
			    }

			    __instance.movementAudio.audioEvent.setParameterByName("FloorPulse", value, false);
		    }
	    }
    }

    private static void UpdateAudioPosition(Elevator __instance)
    {
	    if (__instance.spawnedObject != null)
	    {
		    __instance.movementAudio.UpdateWorldPosition(__instance.spawnedObject.transform.position, null);
	    }

	    __instance.movementAudio.audioEvent.setParameterByName("Speed",
		    __instance.currentSpeed / __instance.preset.elevatorMaxSpeed, false);
    }

    private static void NotifyInteractionForActionWithName(Elevator __instance, string actionName, int? triggerDoorFromFloor = null)
    {
	    triggerDoorFromFloor ??= __instance.currentFloor;
	    var actions = __instance.elevatorFloors[triggerDoorFromFloor.Value].door.preset
		    .GetActions(0);
	    foreach (var interactionAction in actions)
	    {
		    if (interactionAction.interactionName == actionName)
		    {
			    __instance.elevatorFloors[triggerDoorFromFloor.Value].door
				    .OnInteraction(interactionAction, null, true, 0f);
		    }
	    }
    }
}