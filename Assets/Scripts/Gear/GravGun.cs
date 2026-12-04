using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class GravGun : ItemBehaviour
{
    private PlayerController playerControl;

    public InputActionReference playerAction;
    public PlayerInformation playerInfo;
    private InputActionReference Temp;

    public float multiplier = 5f;
    public float energyUse = 5f;
    public float energyTick = 0.5f;
    private float held; 
    private float baseMass, baseRange, baseThrow;

    void Awake()
    {
        playerControl = PlayerController.instance;
        playerInfo = PlayerInformation.instance;
        Temp = playerControl.playerInteract;
    }

    // Start is called before the first frame update
    void Start()
    {
        held = energyTick;
    }

    // Update is called once per frame
    void Update()
    {
        held -= Time.deltaTime;
        if (playerControl.holding && playerInfo.currentEnergy >= energyUse && held <= 0){
            playerInfo.EnergyChange(-energyUse);
            held = energyTick;
        }
        else if (playerControl.holding && playerInfo.currentEnergy < energyUse){
            Maximizer(false);
        }

    }

    public override void SetActive(bool active){
        base.SetActive(active);
        Maximizer(active);
        // change maxMass, range and throwMultiplier 
        // remove damper on throw
    }

    public override void RemoveFromInv(){
        base.RemoveFromInv();
        Picked = false;
    }

    private void Maximizer(bool on){
        if (on){
            baseMass = playerControl.maxMass;
            baseRange = playerControl.range;
            baseThrow = playerControl.throwMultiplier;
            
            playerControl.playerInteract = playerAction;
            playerControl.maxMass = baseMass * multiplier * 0.5f;
            playerControl.range = baseRange * multiplier;
            playerControl.throwMultiplier = baseThrow * multiplier;
        }
        else{
            playerControl.playerInteract = Temp;
            playerControl.maxMass = baseMass;
            playerControl.range = baseRange;
            playerControl.throwMultiplier = baseThrow;
            if (playerControl.holding){
                playerControl.ObjectDrop(true);
            }
        }
    }
}
