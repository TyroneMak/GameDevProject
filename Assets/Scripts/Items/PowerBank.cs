using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PowerBank : MonoBehaviour, ItemMarker
{
    private PlayerInformation playerinfo;
    private PlayerController playerControl;
    public GameObject PowerBankIcon;

    public InputActionReference consumeAction;

    public float energyGain = 10f;

    public GameObject Icon {get; set;}
    public bool Consumable {get;} = true; 
    public bool Equipable {get; set;} = false;
    public string ItemName {get;} = "PowerBank";
    public bool Picked {get; set;}  = false;

    public void Awake()
    {
        Icon = PowerBankIcon;
    }

    // Start is called before the first frame update
    void Start()
    {
        playerinfo = PlayerInformation.instance;
        playerControl = PlayerController.instance;
    }

    // Update is called once per frame
    void Update()
    {
        if (!playerControl.holding && consumeAction.action.WasPressedThisFrame()){
            playerinfo.EnergyChange(energyGain);
            playerinfo.ConsumeItem(this);
        }
    }

    public void SetActive(bool active){
        enabled = active;
    }

    public void RemoveFromInv(){
        enabled = false;
    }
}
