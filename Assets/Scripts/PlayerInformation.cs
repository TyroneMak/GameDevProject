using System;
using System.Collections;
using System.Collections.Generic;
using StarterAssets;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class PlayerInformation : MonoBehaviour
{
    public static PlayerInformation instance;
    private PlayerController playerControl;

    public InputActionReference slot1, slot2, slot3;
    public GameObject slot1Active, slot1In, slot2Active, slot2In, slot3Active, slot3In;
    private InputActionReference[] slots;
    private ItemMarker[] inventory;

    public float currentOxygen, currentEnergy, currentHealth, currentStamina;
    public float maxUniversal = 100f;

    public float staminaDelay = 0.75f, regenDelay = 0.75f, chargeDelay = 1f, oxygenDelay = 2.5f;
    private float lastStamina, lastRegen, lastO2;
    private bool takenDamage;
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
        takenDamage = false;
        //Debug.Log(safeFall);
        slots = new[] {slot1, slot2, slot3};
        inventory = new ItemMarker[3];
    }

    // Update is called once per frame
    void Update()
    {
        StaminaRegen();
        HealthRegen();
        if (!inZone){
            OxygenDecrease();
        }

        for (int i = 0; i < slots.Length; i++){
            if (slots[i].action.WasPressedThisFrame()){
                Inventory(i);
                break;
            }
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

    private void Inventory(int activate){
        GameObject[] activeslot = {slot1Active, slot2Active, slot3Active};
        GameObject[] inSlots = {slot1In, slot2In, slot3In};

        // enable the new active script and disable the old one
        if (inventory[activate] == null){
            return;
        }

        for (int i = 0; i < slots.Length; i++){
            activeslot[i].SetActive(i == activate);
            inSlots[i].SetActive(i != activate);
            if (inventory[i] != null){
                inventory[i].SetActive(i == activate);
            }
        }
    }

    public bool AddItem(ItemMarker item){
        GameObject[] activeslot = {slot1Active, slot2Active, slot3Active};
        GameObject[] inSlots = {slot1In, slot2In, slot3In};

        for (int i = 0; i < slots.Length; i++){
            if (inventory[i] == null){
                inventory[i] = item;
                inventory[i].picked = true;

                // create a child image that fits the slots
                /*GameObject itemIcon = new GameObject("RawImage");
                itemIcon.transform.SetParent(activeslot[i].transform, false); 
                itemIcon.transform.SetParent(inSlots[i].transform, false); 
                RawImage rawImage = itemIcon.AddComponent<RawImage>();
                rawImage.texture = item.texure;*/

                return true;
            }
        }

        for (int i = 0; i < inventory.Length; i ++){
            Debug.Log(inventory[i].itemName);
        }
        
        return false;
    }

    public bool SearchInv(string itemID){
        for (int i = 0; i < inventory.Length; i ++){
            if (inventory[i] == null){
                return false;
            }
            else if (itemID == inventory[i].itemName && inventory[i].picked){
                return true;
            }
        }
        return false;
    }

    public void RemoveItem(string itemID){
        GameObject[] activeslot = {slot1Active, slot2Active, slot3Active};
        GameObject[] inSlots = {slot1In, slot2In, slot3In};

        for (int i = 0; i < inventory.Length; i ++){
            if (inventory[i] == null){
                return;
            }
            else if (itemID == inventory[i].itemName){
                for (int j = i+1; j < inventory.Length; j++){
                    inventory[j-1] = inventory[j];

                    // redo the images 
                    // remove all children or the itemname child whichever is faster
                    // shift the others down
                }
                inventory[inventory.Length-1] = null;
                // remove the last items child 
                return;
            }
        }
    }

    private void FallDamage(){
        HealthChange(Mathf.Floor((oldVel-safeFall)*15f)/10f);
    }
}
