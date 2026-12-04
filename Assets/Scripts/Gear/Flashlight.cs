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
    }

    // Update is called once per frame
    void Update()
    {
        if (fireAction.action.WasPressedThisFrame()){
            if (!active){
                flashlight.enabled = true;
                active = true;
                lastTick = Time.time;
            }
            else{
                flashlight.enabled = false;
                active = false;
            }
        }

        if (active){
            if (playerInfo.currentEnergy >= energyPerTick){
                if (Time.time - lastTick > lightTick){
                    playerInfo.EnergyChange(-energyPerTick);
                    lastTick = Time.time;
                }
            }
            else{
                flashlight.enabled = false;
                active = false;
            }
        }
    }
}
