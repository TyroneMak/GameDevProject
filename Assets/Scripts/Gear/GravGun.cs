using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GravGun : MonoBehaviour, ItemMarker
{
    private PlayerInformation playerinfo;
    private PlayerController playerControl;

    public GameObject stunGunIcon;

    public GameObject Icon {get; set;}
    public bool Consumable {get;} = false;
    public bool Equipable {get; set;} = false;
    public string ItemName {get;} = "GravGun";
    public bool Picked {get; set;}  = false;

    // Start is called before the first frame update
    void Start()
    {
        playerinfo = PlayerInformation.instance;
        playerControl = PlayerController.instance;
        Icon = stunGunIcon;
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void SetActive(bool active){
        enabled = active;
        // change mass, range and throwMultiplier 
    }

    public void RemoveFromInv(){
        enabled = false;
        Picked = false; 
    }
}
