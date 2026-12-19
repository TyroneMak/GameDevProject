using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class GravGun : ItemBehaviour
{
    public InputActionReference playerAction;
    private InputActionReference Temp;

    public float multiplier = 5f;
    public float energyUse = 5f;
    public float energyTick = 0.5f;
    private float held; 
    private float baseMass, baseRange, baseThrow;

    void Awake()
    {
        Temp = PlayerControl.playerInteract;
    }

    // Start is called before the first frame update
    void Start()
    {
        held = 0f;
    }

    // Update is called once per frame
    void Update()
    {
        held -= Time.deltaTime;
        if (PlayerControl.holding && held <= 0){
            if (PlayerInfo.EnergyChange(-energyUse)){
                held = energyTick;
            }
            else{
                Maximizer(false);
            }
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
            baseMass = PlayerControl.maxMass;
            baseRange = PlayerControl.range;
            baseThrow = PlayerControl.throwMultiplier;
            
            PlayerControl.playerInteract = playerAction;
            PlayerControl.maxMass = baseMass * multiplier * 0.5f;
            PlayerControl.range = baseRange * multiplier;
            PlayerControl.throwMultiplier = baseThrow * multiplier;
        }
        else{
            PlayerControl.playerInteract = Temp;
            PlayerControl.maxMass = baseMass;
            PlayerControl.range = baseRange;
            PlayerControl.throwMultiplier = baseThrow;
            if (PlayerControl.holding){
                PlayerControl.ObjectDrop(true);
            }
        }
    }
}
