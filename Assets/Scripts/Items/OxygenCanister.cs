using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class OxygenCanister : MonoBehaviour, ItemMarker
{
    private PlayerInformation playerinfo;
    private PlayerController playerControl;
    public GameObject OxygenCanisterIcon;

    public InputActionReference consumeAction;

    public float oxygenGain = 10f;

    public GameObject Icon {get; set;}
    public bool Consumable {get;} = true; 
    public bool Equipable {get; set;} = false;
    public string ItemName {get;} = "OxygenCanister";
    public bool Picked {get; set;}  = false;

    public void Awake()
    {
        Icon = OxygenCanisterIcon;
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
            playerinfo.OxygenChange(oxygenGain);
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
