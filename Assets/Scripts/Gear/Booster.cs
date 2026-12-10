using System.Reflection;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Jetpack for the booster item
/// Sits switched off on the Player until the booster item is consumed from the hotbar
/// then stays on and spends energy from ElectricitySystem when in use.
/// Hold the jump key in mid-air to thrust; drains energy per second while thrusting.
/// </summary>
public class Booster : ItemBehaviour
{
    public InputActionReference boostButton;
    public InputActionReference actionButton;

    public float energyNeeded = 1f, startingBoost = 2f;
    public float jetAcceleration = 2.5f;
    private float jetVelocity;
    public float energyTick = 0.1f;
    public float maxSpeed = 10f;
    private float lastBoost;
    private bool boosting;


    void Awake()
    {
        Equipable = true;
    }

    void Start()
    {
        boosting = false;
        lastBoost = 0f;
        jetVelocity = 0f;
    }

    void Update()
    {
        Equip();
        if (!Equipable){
            CanBoost();
        }
    }

    void FixedUpdate()
    {
        if (!Equipable){
            Boost();
        }
    }

    private void CanBoost(){
        if (!boostButton.action.IsPressed()){
            if (boosting) {
                StopBoosting();
            }
            return;
        }

        if (!boosting){
            if (!playerControl.isGrounded && playerControl.theRB.velocity.y < 0.5f && playerInfo.EnergyChange(-startingBoost)){
                boosting = true;
                lastBoost = energyTick;
            }
            return;
        }

        lastBoost -= Time.deltaTime;
        if (lastBoost <= 0f){
            if (playerInfo.EnergyChange(-energyNeeded)){
                lastBoost = energyTick;
            }
            else{
                StopBoosting();
            }
        }
    }

    private void Boost(){
        if (boosting){
            if (playerControl.theRB.useGravity){
                playerControl.theRB.useGravity = false;
            }

            // makes sure player isnt marked as grounded when hitting a ceiling
            if (playerControl.isGrounded){
                playerControl.isGrounded = false;
            }

            Vector3 temp = playerControl.theRB.velocity;
            if (jetVelocity > maxSpeed){
                jetVelocity = maxSpeed;
                temp.y = maxSpeed;
                playerControl.theRB.velocity = temp;
            }
            else {
                jetVelocity += jetAcceleration * Time.fixedDeltaTime;
                temp.y = jetVelocity;
                playerControl.theRB.velocity = temp;
            }
        }
        else if (!playerControl.theRB.useGravity){
            playerControl.theRB.useGravity = true;
            jetVelocity = 0;
        }
    }

    private void StopBoosting(){
        lastBoost = 0f;
        if (boosting){
            Vector3 temp = playerControl.theRB.velocity;
            temp.y = -0.02f;
            playerControl.theRB.velocity = temp;
        }
        boosting = false;
    }

    public override void RemoveFromInv(){
        if (!Equipable){
            return;
        }
        enabled = false;
        Picked = false;
    }

    public void Equip(){
        if (Equipable && actionButton.action.IsPressed()){
            playerInfo.gameObject.GetComponent<InventoryNew>().EquipItem(this);
            Equipable = false;
        }// can now use and is removed from inventory
    }
}
