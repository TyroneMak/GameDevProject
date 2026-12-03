using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// Stun gun shooting. Left click fires a ray from the centre of the screen; each shot costs energy
/// only works while the gun is the equipped hotbar item.
/// </summary>
public class StunGun : MonoBehaviour, ItemMarker
{
    private PlayerInformation playerinfo;
    private PlayerController playerControl;

    public Camera viewCam;
    public InputActionReference fireAction;
    public GameObject stunGunIcon;
    public GameObject stunRay;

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
        playerControl = PlayerController.instance;
        shotTime = cooldown;
        // not consumable
    }

    void Update()
    {
        shotTime -= Time.deltaTime;
        if (!playerControl.holding && fireAction.action.WasPressedThisFrame() && shotTime <= 0 && playerinfo.currentEnergy >= energyPerShot){
            Shoot();
        }
    }

    void Shoot(){
        Ray ray = viewCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 hitPoint = ray.origin + ray.direction * range;
        if (Physics.Raycast(ray, out RaycastHit hit, range, ~0, QueryTriggerInteraction.Ignore)){
            hitPoint = hit.point;
            if (hit.transform.CompareTag("Enemy")){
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
                Debug.Log("Ray hit: " + hit.transform.name);
            }*/

            // instantiates a blue ray 
            // Instantiate(ray, ...)
            // if nothings hit it just goes max distance where player facing
            // else it stops where it hits
        }
        Vector3 firePoint = viewCam.transform.position + (viewCam.transform.forward * 0.55f) - (viewCam.transform.up * 0.1f);
        Quaternion playerYRotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
        Quaternion cameraXRotation = Quaternion.Euler(viewCam.transform.localEulerAngles.x, 0, 0);
        Quaternion Finalrotation = stunRay.transform.rotation * playerYRotation * cameraXRotation;

        GameObject instantiatedRay = Instantiate(stunRay, firePoint, Finalrotation);
        instantiatedRay.GetComponent<StunRay>().hitPoint = hitPoint;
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
