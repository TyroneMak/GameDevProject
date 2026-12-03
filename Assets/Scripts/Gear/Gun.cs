using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Gun : MonoBehaviour, ItemMarker
{
    private PlayerInformation playerinfo;
    private PlayerController playerControl;

    public Camera viewCam;
    public InputActionReference fireAction;
    public GameObject gunIcon;
    public GameObject bullet;

    private float  shotTime;
    public float range = 50f;
    public float cooldown = 0.5f;
    public float energyPerShot = 2.5f;

    public GameObject Icon {get; set;}
    public bool Consumable {get;} = false;
    public bool Equipable {get; set;} = false;
    public string ItemName {get;} = "Gun";
    public bool Picked {get; set;}  = false;

    void Awake()
    {
        Icon = gunIcon;
    }

    // Start is called before the first frame update
    void Start()
    {
        playerinfo = PlayerInformation.instance;
        playerControl = PlayerController.instance;
        shotTime = cooldown;
    }

    // Update is called once per frame
    void Update()
    {
        shotTime -= Time.deltaTime;
        if (!playerControl.holding && fireAction.action.WasPressedThisFrame() && shotTime <= 0 && playerinfo.currentEnergy >= energyPerShot){
            Shoot();
        }
    }

    void Shoot(){
        Vector3 firePoint = viewCam.transform.position + (viewCam.transform.forward * 0.55f) - (viewCam.transform.up * 0.1f);
        Quaternion playerYRotation = Quaternion.Euler(0, playerControl.transform.eulerAngles.y, 0);
        Quaternion cameraXRotation = Quaternion.Euler(viewCam.transform.localEulerAngles.x + 90, 0, 0);
        Quaternion Finalrotation = bullet.transform.rotation * playerYRotation * cameraXRotation;
        Instantiate(bullet, firePoint, Finalrotation);
        playerinfo.EnergyChange(-energyPerShot);
        shotTime = cooldown;
    }

    public void SetActive(bool active){
        enabled = active;
    }

    public void RemoveFromInv(){
        enabled = false;
        Picked = false;
         
    }
}
