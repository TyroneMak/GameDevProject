using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class GravGun : MonoBehaviour, ItemMarker
{
    private PlayerController playerControl;

    public GameObject GravGunIcon;
    public InputActionReference playerAction;
    public PlayerInformation playerInfo;
    private InputActionReference Temp;

    public float multiplier = 5f;
    public float energyUse = 5f;
    public float energyTick = 0.5f;
    private float held; 

    public GameObject Icon {get; set;}
    public bool Consumable {get;} = false;
    public bool Equipable {get; set;} = false;
    public string ItemName {get;} = "GravGun";
    public bool Picked {get; set;}  = false;

    void Awake()
    {
        Icon = GravGunIcon;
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
        else if (playerControl.holding && !(playerInfo.currentEnergy >= energyUse)){
            Maximizer(false);
        }

    }

    public void SetActive(bool active){
        Maximizer(active);
        enabled = active;
        // change maxMass, range and throwMultiplier 
        // remove damper on throw
    }

    public void RemoveFromInv(){
        enabled = false;
        Picked = false; 
    }

    private void Maximizer(bool on){
        if (on){
            playerControl.playerInteract = playerAction;
            playerControl.maxMass *= multiplier * 0.5f;
            playerControl.range *= multiplier;
            playerControl.throwMultiplier *= multiplier;
        }
        else{
            playerControl.playerInteract = Temp;
            playerControl.maxMass /= multiplier * 0.5f;
            playerControl.range /= multiplier;
            playerControl.throwMultiplier /= multiplier;
            if (playerControl.holding){
                playerControl.ObjectDrop(true);
            }
        }
    }
}
