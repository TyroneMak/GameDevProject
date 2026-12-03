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

    public InputActionReference slot1, slot2, slot3, dropItem;
    //public GameObject booster, stunGun; // items player can pick up 
    public GameObject[] activeslot;
    public GameObject[] inactiveSlots;
    private InputActionReference[] slots;
    private ItemMarker[] inventory;
    public GameObject[] itemPrefabs;
    private int freeSlot;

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
        //itemPrefabs = new GameObject[] {booster, stunGun};
        freeSlot = 0;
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
        if (dropItem.action.WasPressedThisFrame()){
            DropItem();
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
        else if (currentStamina < 0){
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

    // inventory management
    private void Inventory(int activate){
        //Debug.Log($"Activating slot {activate+1} {inventory[activate]?.itemName ?? "None"}");

        // enable the new active script and disable the old one
        if (inventory[activate] == null){
            return;
        }

        if (activeslot[activate].activeSelf == true){
            activeslot[activate].SetActive(false);
            inactiveSlots[activate].SetActive(true);
            inventory[activate].SetActive(false);
            return;
        }

        for (int i = 0; i < slots.Length; i++){
            activeslot[i].SetActive(i == activate);
            inactiveSlots[i].SetActive(i != activate);
            if (inventory[i] != null){
                inventory[i].SetActive(i == activate);
            }
        }
    }

    public bool AddItem(ItemMarker item){
        //for (int i = 0; i < freeSlot; i ++){
        //    if (inventory[i] != null){
        //        Debug.Log(inventory[i].itemName);
        //    }
        //}

        if (freeSlot >= inventory.Length || item.Picked){
            return false;
        }
        else{
            SpawnIcon(item, freeSlot);
            inventory[freeSlot] = item;
            if (!item.Consumable){
                item.Picked = true;
            }
            //Debug.Log($"Added {item.itemName} to inventory slot {freeSlot+1}");

            // create a child image that fits the slots
            /*GameObject itemIcon = new GameObject("RawImage");
            itemIcon.transform.SetParent(activeslot[i].transform, false); 
            itemIcon.transform.SetParent(inSlots[i].transform, false); 
            RawImage rawImage = itemIcon.AddComponent<RawImage>();
            rawImage.texture = item.texure;*/

            freeSlot ++;
            return true;
        }
    }

    public void RemoveItem(ItemMarker item){ // change string itemID to ItemMarker item
        int itemIndex = SearchInvIndex(item);
        DestroyIcon(itemIndex);
        // only deactivate 
        Debug.Log($"Removed {item.ItemName} from inventory slot {itemIndex+1}");

        if (freeSlot == 0 || itemIndex < 0){
            return;
        }
        else{
            for (int j = itemIndex+1; j < freeSlot; j++){
                inventory[j-1] = inventory[j];

                // redo the images 
                // remove all children or the itemname child whichever is faster
                // shift the others down
                Destroy(activeslot[j-1].transform.GetChild(0).gameObject);
                Destroy(inactiveSlots[j-1].transform.GetChild(0).gameObject);
                SpawnIcon(inventory[j-1], j-1);
            }
            freeSlot --;
            inventory[freeSlot] = null;
            Destroy(inactiveSlots[freeSlot].transform.GetChild(0).gameObject);
            Destroy(activeslot[freeSlot].transform.GetChild(0).gameObject);
            //if (freeSlot > 0){
                //SpawnIcon(inventory[freeSlot-1], freeSlot-1);
            //}
            // remove the last items child 
            return;
        }
    }

    private void DropItem(){
        int activeSlot = CurrentlyActive();
        // find prefab that has script itemID same as inventory[activeSlot].ItemName
        GameObject prefab = null;
        if (activeSlot < 0){
            return;
        }

        for (int i = 0; i < itemPrefabs.Length; i++){
            var pickup = itemPrefabs[i].GetComponent<Pickup>();
            if (pickup.itemID == inventory[activeSlot].ItemName){
                prefab = itemPrefabs[i];
                break;
            }
        }

        RemoveItem(inventory[activeSlot]);
        Instantiate(prefab, playerControl.transform.position + playerControl.transform.forward, Quaternion.identity);
    }

    private int CurrentlyActive(){
        for (int i = 0; i < activeslot.Length; i++){
            if (activeslot[i].activeSelf){
                return i;
            }
        }
        return -1;
    }

    private int SearchInvIndex(ItemMarker item){ 
        for (int i = 0; i < freeSlot; i ++){
            //Debug.Log($"Searching for {itemID} in slot {i+1}: {inventory[i].itemName}");
            if (item == inventory[i]){
                return i;
            }
        }
        return -1;
    }

    // if item is a consumable or can be consumed
    public void ConsumeItem(ItemMarker item){
        RemoveItem(item);
    }

    public void EquipItem(ItemMarker item){
        item.Equipable = false;
        RemoveItem(item);
        item.SetActive(true);
    }

    private void SpawnIcon(ItemMarker item, int slotIndex){
        GameObject prefab = item.Icon;
        Debug.Log($"Spawning icon for {item.ItemName} in slot {slotIndex+1}");

        Instantiate(prefab, activeslot[slotIndex].transform).transform.localPosition = Vector3.zero;
        Instantiate(prefab, inactiveSlots[slotIndex].transform).transform.localPosition = Vector3.zero;
    }

    private void DestroyIcon(int itemIndex){
        inactiveSlots[itemIndex].SetActive(true);
        activeslot[itemIndex].SetActive(false);
        inventory[itemIndex].RemoveFromInv();
        Destroy(activeslot[itemIndex].transform.GetChild(0).gameObject);
        Destroy(inactiveSlots[itemIndex].transform.GetChild(0).gameObject);
    }

    // fall damage calculation
    private void FallDamage(){
        HealthChange(Mathf.Floor((oldVel-safeFall)*25f)/10f);
    }
}
