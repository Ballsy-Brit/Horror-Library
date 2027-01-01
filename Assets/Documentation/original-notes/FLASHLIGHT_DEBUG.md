# Flashlight Debug Troubleshooting Guide

## Checklist Before Play Mode

### 1. Inspector Setup Verification

**On the Player GameObject:**
- [ ] FlashlightSystem script is attached
- [ ] In the Inspector, look for "Flashlight Setup" section
- [ ] The "Flashlight" field is assigned (not empty)
- [ ] The Spotlight Light component exists in the scene

**On the Spotlight GameObject:**
- [ ] Light component type is set to **Spot**
- [ ] Light is **DISABLED** (checkbox unchecked)
- [ ] Light has a positive Intensity value (e.g., 1.0+)
- [ ] Light has a positive Range value (e.g., 20+)

### 2. Quick Console Debug

**In Play Mode:**

1. **Press T (default toggle key)**
   - Watch the Console window in the Unity Editor
   - You should see:
	 ```
	 [FlashlightSystem] Key pressed - toggling flashlight
	 [FlashlightSystem] ToggleFlashlight called. isFlashlightOn = True
	 [FlashlightSystem] Setting flashlight.enabled = True
	 [FlashlightSystem] Flashlight is now ON
	 ```

2. **If nothing appears in Console:**
   - The key press is not being detected
   - Check: Is the Game window focused? (Click on it if not)
   - Try pressing other keys (W, A, S, D) — if those work, T might not
   - Check if another script is consuming T key input

3. **If you see "Flashlight Light component is NULL!":**
   - The Flashlight field in the Inspector is empty
   - Assign the Spotlight to it

4. **If you see initialization messages but no toggle messages:**
   - The Update() loop is running but input isn't detected
   - Try the alternative debug keys (see below)

## Alternative Testing Methods

### Option A: Use Debug Script
1. Attach **FlashlightDebug.cs** to the Player GameObject (same as FlashlightSystem)
2. In Play mode, it will auto-toggle in 2 seconds (watch Console for results)
3. You can also manually press:
   - **F** to toggle flashlight
   - **G** to print current flashlight state

### Option B: Manual Toggle from Console
1. In Play mode, open Console (Window > General > Console)
2. Click the **>_** icon to open the input field at the bottom
3. Type this and press Enter:
   ```csharp
   FindObjectOfType<FlashlightSystem>().ToggleFlashlight();
   ```
4. The console will execute this and toggle the light
5. Repeat step 3 to toggle it again

### Option C: Check Input System
1. In Play mode, create an empty GameObject
2. Attach this script temporarily:
   ```csharp
   using UnityEngine;
   public class InputDebug : MonoBehaviour
   {
	   private void Update()
	   {
		   if (Input.GetKeyDown(KeyCode.T))
			   Debug.Log("T key detected!");
	   }
   }
   ```
3. Press T in game
4. If "T key detected!" appears, the input system is working
5. If nothing appears, input is being blocked or legacy input is disabled

## Common Issues & Solutions

### Issue: "FlashlightSystem Initialized. Press T to toggle flashlight." appears, but nothing happens when I press T

**Solution:**
1. Ensure the Game window is **focused** (click on it)
2. Try the debug key **F** instead (from FlashlightDebug.cs)
3. If F works but T doesn't, you may have another script consuming T
4. Search your project for `KeyCode.T` to find conflicts

### Issue: Initialization logs don't appear at all

**Solution:**
1. Verify FlashlightSystem component is on the **Player** GameObject (not a child)
2. Verify the script is enabled (checkbox next to component name should be checked)
3. Check that Start() is being called:
   - The GameObject must be active and enabled
   - The script must be enabled

### Issue: Spotlight doesn't turn on even though console says it's ON

**Solution:**
1. Verify the Light component is assigned in Inspector (not empty)
2. Check the Light settings:
   - Light type must be **Spot** (not Directional or Point)
   - Intensity must be > 0 (try 1.0 or higher)
   - Range must be > 0 (try 30+)
3. Try increasing Range and Intensity to extreme values (99, 100) to see if it shows up
4. Verify the Spotlight is not inside geometry or behind walls

### Issue: Light appears but doesn't follow camera smoothly

**Solution:**
1. This is likely intentional (damping effect)
2. To make it snap to camera instantly, set:
   - `Damping Time` to 0.01
   - `Damping Speed` to 5.0
3. To make it lag even more, increase `Damping Time` to 0.3+

### Issue: "Could not find main camera!" error

**Solution:**
1. Verify your Main Camera has the tag **"MainCamera"**
2. In Inspector, select your Camera, click the "Tag" dropdown in top-right, select "MainCamera"
3. Or manually assign the camera via a PlayerCamera reference

## Reading Console Output

All FlashlightSystem messages start with `[FlashlightSystem]`. Examples:

```
[FlashlightSystem] Initialized. Press T to toggle flashlight.
  → System is ready, waiting for input

[FlashlightSystem] Key pressed - toggling flashlight
  → T key was detected in Update()

[FlashlightSystem] ToggleFlashlight called. isFlashlightOn = True
  → Toggle method was called, light should now be ON

[FlashlightSystem] Setting flashlight.enabled = True
  → Light component's enabled property is being set

[FlashlightSystem] Flashlight is now ON
  → Final status message

[FlashlightSystem] Flashlight Light component not assigned in Inspector!
  → ERROR: Flashlight field is empty in Inspector

[FlashlightSystem] Could not find main camera!
  → ERROR: No camera found with "MainCamera" tag
```

## Step-by-Step Test Procedure

1. **Create a new empty scene** (to isolate the issue)
2. **Add Player GameObject** with:
   - PlayerCamera script (or a Camera component)
   - FlashlightSystem script
   - A Spotlight child object (Light component, type Spot, Disabled)
3. **Assign Spotlight** to FlashlightSystem's "Flashlight" field in Inspector
4. **Press Play**
5. **Watch Console** for initialization message
6. **Press T** (or F to test)
7. **Check Console** for toggle messages
8. **Look at the Scene view** to see if Spotlight turns on

## Still Not Working?

If you've tried all the above and it still doesn't work:

1. **Copy the exact Console output** and share it
2. **Check Project Settings > Input Manager:**
   - Is there a mapping for the T key?
   - Or try `Input.anyKeyDown` to test if any input works
3. **Check if Input is being blocked by UI** (Canvas/EventSystem)
4. **Try attaching FlashlightDebug.cs** and test with F key
5. **Try the manual Console command** (Option B above)

If the Console command works but T key doesn't, the issue is definitely input-related, not with the light toggling logic.
