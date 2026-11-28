using System;
using System.Collections;
using System.Collections.Generic;
using StarterAssets;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class PlayerInformation : MonoBehaviour
{
    public static PlayerInformation instance;
    private PlayerController playerControl;

    public float currentOxygen;
    public float currentEnergy;
    public float currentHealth;
    public float  currentStamina;
    public float maxUniversal = 100f;

    public float staminaDelay = 0.75f;
    public float regenDelay = 0.75f;
    public float chargeDelay = 1f;
    public float oxygenDelay = 2.5f;
    private float lastStamina;
    private float lastRegen;
    private bool takenDamage = false;
    private float lastO2;
    private float absMin;

    private float newVel, oldVel;
    public float safeFall = 1f; // seconds the player is safe to fall

    public bool inZone = false;

    public Text healthTxt, oxygenTxt, electricityTxt, staminaTxt;

    private void Awake(){
        instance = this;
    }

    // Start is called before the first frame update
    void Start()
    {
        currentEnergy = maxUniversal;
        currentOxygen = maxUniversal;
        currentHealth = maxUniversal;
        currentStamina = maxUniversal;
        lastStamina = 0f;
        lastRegen = 0f;
        lastO2 = Time.time;
        playerControl = PlayerController.instance;
        absMin = 0.01f;
        newVel = 0f;
        oldVel = 0f;
        Vector3 gravacceleration = Physics.gravity;
        safeFall *= -gravacceleration.y;
        //Debug.Log(safeFall);
    }

    // Update is called once per frame
    void Update()
    {
        StaminaRegen();
        HealthRegen();
        if (!inZone){
            OxygenDecrease();
        }
    }

    // fixed rate
    void FixedUpdate()
    {
        if (playerControl.theRB.useGravity){
            newVel = playerControl.theRB.velocity.y;
            //Debug.Log($"New Vel: {newVel}, Old Vel: {oldVel}, Grounded: {playerControl.isGrounded}");
            if (oldVel < -safeFall && Math.Abs(newVel) < absMin && playerControl.isGrounded){
                //Debug.Log($"New Vel: {newVel}, Old Vel: {oldVel}, Grounded: {playerControl.isGrounded}");
                FallDamage();
            }
            oldVel = playerControl.theRB.velocity.y;
        }
    }

    public void HealthChange(float change){
        currentHealth += change;
        if (change < 0){
            takenDamage = true;
            lastRegen = Time.time;
        }

        if (currentHealth > maxUniversal){
            currentHealth = 100;
        }
        else if (currentHealth < 0){
            currentHealth = 0;
            // disable UI, player controller, ...., and enable death screen
        }

        healthTxt.text = currentHealth.ToString("F0");
    }

    public void OxygenChange(float change){
        currentOxygen += change;

        if (currentOxygen > maxUniversal){
            currentOxygen = 100;
        }
        else if (currentOxygen < 0){
            currentOxygen = 0;
            // disable UI and enable death screen
        }

        oxygenTxt.text = currentOxygen.ToString("F0");
    }

    public void StaminaChange(float change){
        currentStamina += change;

        if (currentStamina > maxUniversal){
            currentStamina = 100;
        }
        else if (currentStamina <= 0){
            currentStamina = 0;
        }

        staminaTxt.text = currentStamina.ToString("F0");
    }

    public void EnergyChange(float change){
        if (inZone && change < 0){
            return;
        }

        currentEnergy += change;

        if (currentEnergy > maxUniversal){
            currentEnergy = 100;
        }
        else if (currentEnergy < 0){
            currentEnergy = 0;
        }

        electricityTxt.text = currentEnergy.ToString("F0");
    }

    private void StaminaRegen(){
        if (!playerControl.usedStamina){
            if (lastStamina == 0f){
               lastStamina = Time.time; 
            }
            if (Time.time - lastStamina > staminaDelay){
                StaminaChange(+1);
                lastStamina = Time.time;
                staminaDelay = 0.1f;
            }
        }
        else if(playerControl.usedStamina){
            staminaDelay = 1f;
            lastStamina = 0f;
        }
    }

    private void HealthRegen(){
        if (!takenDamage){
            if (lastRegen == 0f){
               lastRegen = Time.time; 
            }
            if (Time.time - lastRegen > regenDelay){
                HealthChange(+1);
                lastRegen = Time.time;
                regenDelay = 0.25f;
            }
        }
        else if (takenDamage){
            regenDelay = 1f;
            if (Time.time - lastRegen > regenDelay){
                takenDamage = false;
            }
        }
    }

    private void OxygenDecrease(){
        if (Time.time - lastO2 > oxygenDelay){
            OxygenChange(-1);
            lastO2 = Time.time;
        }
    }

    public void Inventory(){
        // switch case 
        // 3 slots
        // have a variable for each slot
    }

    private void FallDamage(){
        HealthChange(Mathf.Floor((oldVel-safeFall)*15f)/10f);
    }
}
