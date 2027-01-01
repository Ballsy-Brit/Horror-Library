# Flashlight System Setup Guide

## Quick Setup

### 1. **Add Spotlight to Player**
   - In the player hierarchy, find or create a GameObject (e.g., "Flashlight")
   - Add a **Light** component to it
   - Set the light type to **Spot**
   - **Disable** the light initially (unchecked enabled checkbox)
   - Position it in front of the player camera (e.g., local position: 0.2, -0.3, 0.5)

### 2. **Add FlashlightSystem Script**
   - Select the **Player GameObject** (the root of the player hierarchy)
   - Add the **FlashlightSystem** component (drag script or Add Component)
   - In the Inspector, assign:
	 - **Flashlight**: Drag the Spotlight you created (or created in hierarchy) into this field
	 - **Activation Sound**: (Optional) Drag an audio clip (e.g., a torch ignition sound)
	 - **Audio Source**: (Optional) Assign an existing AudioSource or leave empty to auto-create one

### 3. **Adjust Inspector Settings**

   **Flashlight Behavior:**
   - `Toggle Key`: KeyCode (default: T) — press this to turn flashlight on/off

   **Light Settings:**
   - `Light Intensity`: 0.1–3.0 (default: 1.5) — brightness of the flashlight
   - `Light Range`: 5–100 (default: 30) — how far the light reaches
   - `Spot Angle`: 5–90 (default: 45) — width of the spotlight cone

   **Hand Damping (Movement Smoothing):**
   - `Damping Time`: 0.01–0.5 (default: 0.1) — response delay when camera moves
	 - **Lower** = flashlight snaps to camera quickly (twitchy)
	 - **Higher** = flashlight lags behind camera (weighty/sluggish)
   - `Damping Speed`: 0.1–5.0 (default: 1.0) — multiplier on rotation damping
	 - **Lower** = rotation lags more
	 - **Higher** = rotation follows camera faster

   **Position Offset:**
   - `Position Offset`: Where the flashlight sits relative to the camera
	 - X: +0.2 = slightly to the right
	 - Y: -0.3 = below eye level
	 - Z: +0.5 = in front of camera
   - `Rotation Offset`: Angle adjustment in degrees
	 - X: 15 = tilts down (good for seeing the ground ahead)
	 - Y, Z: 0 = no additional rotation

   **Audio:**
   - `Activation Sound Volume`: 0.1–1.0 (default: 0.8)

## Tuning Tips

### For a "Held Flashlight" Feel:
- Increase `Damping Time` to 0.15–0.2
- Set `Damping Speed` to 0.8–1.0
- Adjust `Position Offset` so the light appears to come from the player's hand

### For a "Fixed Mounted Flashlight" Feel:
- Decrease `Damping Time` to 0.05
- Increase `Damping Speed` to 2.0–3.0
- Keep the light straight ahead

### For Different Lighting Profiles:

**Tight, Bright Beam:**
- Intensity: 2.0–2.5
- Range: 40–50
- Spot Angle: 20–30

**Wide, Dim Beam (Ambient):**
- Intensity: 0.8–1.0
- Range: 20–30
- Spot Angle: 60–80

## Runtime Usage

### From Other Scripts:
```csharp
FlashlightSystem flashlight = GetComponent<FlashlightSystem>();

// Toggle the flashlight
flashlight.ToggleFlashlight();

// Check if it's on
if (flashlight.IsFlashlightOn)
{
	Debug.Log("Flashlight is on!");
}

// Adjust properties at runtime
flashlight.SetIntensity(2.0f);
flashlight.SetRange(50f);
flashlight.SetSpotAngle(40f);
```

## Troubleshooting

**Flashlight doesn't toggle:**
- Ensure the Light component is assigned in the Inspector
- Check that the toggle key is not being blocked by other input handlers
- Verify `#if ENABLE_LEGACY_INPUT_MANAGER` is defined (or adapt for new Input System)

**Light seems to stick to camera too rigidly:**
- Increase `Damping Time` (max 0.5)
- Decrease `Damping Speed` (min 0.1)

**Audio doesn't play:**
- Assign an `Audio Source` in the Inspector
- Make sure `Activation Sound` audio clip is set
- Check volume level in `Activation Sound Volume` (should be > 0)

**Flashlight clips through walls:**
- Adjust `Position Offset` to move it further away from the camera
- Consider using a raycast-based system for future versions (not implemented here)

## Implementation Notes

- The flashlight uses `Vector3.SmoothDamp` for position smoothing (physics-based damping)
- Rotation smoothing uses `Quaternion.Slerp` for smooth interpolation
- The system assumes the player's camera is tagged or found via `Camera.main`
- The flashlight is automatically made a child of the camera for clean hierarchy management
