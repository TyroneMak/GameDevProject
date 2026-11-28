using System.Reflection;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Jetpack for the booster item
/// Sits switched off on the Player until the booster item is consumed from the hotbar
/// then stays on and spends energy from ElectricitySystem when in use.
/// Hold the jump key in mid-air to thrust; drains energy per second while thrusting.
/// </summary>
public class Boosting : MonoBehaviour
{
    private PlayerController playerControl;
    private PlayerInformation playerinfo;
    public InputActionReference boostButton;

    public float energyNeeded = 1f;
    public float jetAcceleration = 2.5f;
    private float jetVelocity;
    public float energyTick = 0.1f;
    public float maxSpeed = 10f;
    private float lastBoost;
    private bool boosting;


    void Awake()
    {
        
    }

    void Start()
    {
        boosting = false;
        lastBoost = 0f;
        jetVelocity = 0f;
        playerControl = PlayerController.instance;
        playerinfo = PlayerInformation.instance;
    }

    void Update()
    {
        if (boostButton.action.IsPressed()){
            if (!boosting && playerinfo.currentEnergy >= energyNeeded && !playerControl.isGrounded && playerControl.theRB.velocity.y < 0.5f){
                boosting = true;
            }
            if (boosting && (Time.time - lastBoost > energyTick)){
                playerinfo.EnergyChange(-energyNeeded);
                lastBoost = Time.time;
            }
        }
        else{
            if (!boosting){
                return;
            }
            else{
                Vector3 temp = playerControl.theRB.velocity;
                temp.y = -0.02f;
                playerControl.theRB.velocity = temp;
                boosting = false;
            }
        }
    }

    void FixedUpdate()
    {
        if (!boosting && playerControl.theRB.useGravity){
            return;
        }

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
}
