using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Stun gun shooting. Left click fires a ray from the centre of the screen; each shot costs energy
/// only works while the gun is the equipped hotbar item.
/// </summary>
public class StunGun : MonoBehaviour, ItemMarker
{
    private PlayerInformation playerinfo;

    public Camera viewCam;
    public InputActionReference fireAction;
    public GameObject stunGunIcon;

    private float shotTime;
    public float range = 25f;
    public float cooldown = 1f;
    public float energyPerShot = 2.5f;

    public GameObject Icon {get; set;}
    public bool Consumable {get;} = false;
    public bool Equipable {get; set;} = false;
    public string ItemName {get;} = "StunGun";
    public bool Picked {get; set;}  = false;

    void Awake()
    {
        Icon = stunGunIcon;
    }

    void Start()
    {
        playerinfo = PlayerInformation.instance;
        shotTime = cooldown;
        // not consumable
    }

    void Update()
    {
        shotTime -= Time.deltaTime;
        if (fireAction.action.WasPressedThisFrame() && shotTime <= 0 && playerinfo.currentEnergy >= energyPerShot){
            Shoot();
        }
    }

    void Shoot()
    {
        Ray ray = viewCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (Physics.Raycast(ray, out RaycastHit hit)){
            if (hit.transform.CompareTag("Enemy") && hit.distance <= range){
                hit.transform.GetComponent<MonsterFunctions>().StunEffect();
                //Debug.Log("Enemy stunned");
            }
            // testing purposes
            /*else if (hit.transform.tag == "Ground"){
                if (hit.distance <= range){
                    Debug.Log("Looking at ground");
                }
                else{
                    Debug.Log("cant hit ground");
                }
            }
            else{
                Debug.Log("Looking at nothing");
            }*/

            // instantiates a blue ray 
            // Instantiate(ray, ...)
            // if nothings hit it just goes max distance where player facing
            // else it stops where it hits
        }
        playerinfo.EnergyChange(-energyPerShot);
        shotTime = cooldown; // Reset cooldown
    }

    public void SetActive(bool active){
        enabled = active;
    }

    public void RemoveFromInv(){
        enabled = false;
        Picked = false;
         
    }
}
