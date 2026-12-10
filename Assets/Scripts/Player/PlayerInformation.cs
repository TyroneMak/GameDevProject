using System;
using System.Collections;
using System.Collections.Generic;
using StarterAssets;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Unity.Mathematics;

public class PlayerInformation : MonoBehaviour
{
    public static PlayerInformation instance;
    private PlayerController playerControl;

    public float currentOxygen, currentEnergy, currentHealth, currentStamina;
    public float maxUniversal = 100f;

    public float chargeDelay = 1f, oxygenDelay = 2.5f;
    private float staminaDelay, regenDelay, lastO2;
    public float highStaminaDelay = 1f, lowStaminaDelay = 0.25f;
    public float highRegenDelay = 2.5f, lowRegenDelay = 0.5f;

    public float safeFall = 0.5f; // seconds the player is safe to fall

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
        staminaDelay = highStaminaDelay;
        lastO2 = oxygenDelay;
        playerControl = PlayerController.instance;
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
        
    }

    public void HealthChange(float change){
        currentHealth += change;
        if (change < 0){
            regenDelay = highRegenDelay;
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

    public bool StaminaChange(float change){
        if (change < 0 && -change > currentStamina){
            return false;
        }

        currentStamina += change;

        if (currentStamina > maxUniversal){
            currentStamina = 100;
        }
        else if (currentStamina < 0){
            currentStamina = 0;
        }

        staminaTxt.text = currentStamina.ToString("F0");
        return true;
    }

    public bool EnergyChange(float change){
        if (change < 0){
            if (inZone){
                return true;
            }
            if (-change > currentEnergy){
                return false;
            }
        }

        currentEnergy += change;

        if (currentEnergy > maxUniversal){
            currentEnergy = maxUniversal;
        }
        else if (currentEnergy < 0){
            currentEnergy = 0;
        }

        electricityTxt.text = currentEnergy.ToString("F0");
        return true;
    }

    private void StaminaRegen(){
        if (currentStamina >= maxUniversal){
            return;    
        }

        if (playerControl.usedStamina){
            staminaDelay = highStaminaDelay;
            return;
        }

        staminaDelay -= Time.deltaTime;
        if (staminaDelay <= 0){
            StaminaChange(+1);
            staminaDelay = lowStaminaDelay;
        }
    }

    private void HealthRegen(){
        if (currentHealth >= maxUniversal){
            return;
        }

        regenDelay -= Time.deltaTime;
        if (regenDelay <= 0){
            HealthChange(+1);
            regenDelay = lowRegenDelay;
        }
    }

    private void OxygenDecrease(){
        lastO2 -= Time.deltaTime;
        if (lastO2 <= 0){
            OxygenChange(-1);
            lastO2 = oxygenDelay;
        }
    }

    // fall damage calculation
    void OnCollisionEnter(Collision col){
        bool floor = false;
        
        foreach (var c in col.contacts){
            if (c.normal.y > 0.5f) { 
                floor = true; 
                break; 
            }
        }

        if (!floor) {
            return;
        }

        float impact = Mathf.Abs(col.relativeVelocity.y);
        if (impact > safeFall){
            //Debug.Log(impact);
            //Debug.Log(impact*2.5f);
            //Debug.Log((impact*2.5f)-safeFall);
            //Debug.Log(-Mathf.Floor(((impact*2.5f)-safeFall) * 25f) / 10f);
            HealthChange(-Mathf.Floor(((impact*2.5f)-safeFall) * 25f) / 10f);
        }
    }
}
