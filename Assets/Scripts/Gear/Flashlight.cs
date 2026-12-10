using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Flashlight : MonoBehaviour
{
    private PlayerInformation playerInfo;

    public Light flashlight;
    public InputActionReference fireAction;

    private bool active;
    private float lastTick;
    public float lightTick = 0.75f;
    public float energyPerTick = 1f;

    // Start is called before the first frame update
    void Start()
    {
        playerInfo = PlayerInformation.instance;
        active = false;
        flashlight.enabled = false;
        lastTick = 0f;
    }

    // Update is called once per frame
    void Update()
    {
        if (fireAction.action.WasPressedThisFrame()){
            if (active){
                SetLight(false);
            }
            else{
                SetLight(true);
            }
        }

        if (!active){ 
            return;
        }

        lastTick -= Time.deltaTime;
        if (lastTick <= 0){
            if (playerInfo.EnergyChange(-energyPerTick)){
                lastTick = lightTick;
            }
            else{
               SetLight(false); 
            }
        }
    }

    private void SetLight(bool activate){
        flashlight.enabled = activate;
        active = activate;
        if (activate){
            lastTick = lightTick;
        }
    }
}
