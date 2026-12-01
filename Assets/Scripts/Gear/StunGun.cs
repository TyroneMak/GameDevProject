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

    private float  shotTime;
    public float range = 25f;
    public float cooldown = 0.5f;
    public float energyPerShot = 2.5f;

    public Texture texure {get;}
    public bool consumable {get;} = false;
    public bool equipable {get; set;} = false;
    public string icon {get;} = "StunGun";
    public string itemName {get;} = "StunGun";
    public bool picked {get; set;}  = false;

    void Awake()
    {
        
    }

    void Start()
    {
        playerinfo = PlayerInformation.instance;
        shotTime = 0f;
        // not consumable
    }

    void Update()
    {
        if (fireAction.action.WasPressedThisFrame() && Time.time - shotTime > cooldown && playerinfo.currentEnergy >= energyPerShot){
            Shoot();
        }
    }

    void Shoot()
    {
        Ray ray = viewCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit)){
            if (hit.transform.CompareTag("Enemy") && hit.distance <= range){
                hit.transform.GetComponent<MonsterFunctions>().StunEffect();
                Debug.Log("Enemy stunned");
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
        shotTime = Time.time;
    }

    public void SetActive(bool active){
        enabled = active;
    }

    public void RemoveFromInv(){
        enabled = false;
        picked = false;
         
    }
}
