using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class InventoryNew : MonoBehaviour
{
    private PlayerController playerControl;

    public InputActionReference slot1, slot2, slot3, dropItem;
    //public GameObject booster, stunGun; // items player can pick up 
    public GameObject[] activeslot;
    public GameObject[] inactiveSlots;
    private InputActionReference[] slots;
    private ItemBehaviour[] inventory;
    public GameObject[] itemPrefabs;
    private int freeSlot;

    // Start is called before the first frame update
    void Start()
    {
        slots = new[] {slot1, slot2, slot3};
        inventory = new ItemBehaviour[3];
        //itemPrefabs = new GameObject[] {booster, stunGun};
        freeSlot = 0;
        playerControl = PlayerController.instance;
    }

    // Update is called once per frame
    void Update()
    {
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
                inventory[i].SetActive(inventory[i].data.itemName == inventory[activate].data.itemName);
            }
        }
    }

    public bool AddItem(ItemBehaviour item){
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
            if (!item.data.consumable){
                item.Picked = true;
            }
            //Debug.Log($"Added {item.itemName} to inventory slot {freeSlot+1}");

            freeSlot ++;
            return true;
        }
    }

    public void RemoveItem(ItemBehaviour item){ // change string itemID to ItemMarker item
        int itemIndex = CurrentlyActive();
        DestroyIcon(itemIndex);
        // only deactivate 
        //Debug.Log($"Removed {item.ItemName} from inventory slot {itemIndex+1}");

        if (freeSlot == 0 || itemIndex < 0){
            return;
        }
        else{
            for (int j = itemIndex+1; j < freeSlot; j++){
                inventory[j-1] = inventory[j];
                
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
        if (activeSlot < 0){
            return;
        }

        //Debug.Log($"dropping {inventory[activeSlot].ItemName} from inventory slot {activeSlot+1}");
        GameObject prefab = inventory[activeSlot].data.pickupPrefab;
        if (prefab == null){
            return;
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

    private int SearchInvIndex(ItemBehaviour item){ 
        for (int i = 0; i < freeSlot; i ++){
            //Debug.Log($"Searching for {itemID} in slot {i+1}: {inventory[i].itemName}");
            if (item == inventory[i]){
                return i;
            }
        }
        return -1;
    }

    // if item is a consumable or can be consumed
    public void ConsumeItem(ItemBehaviour item){
        RemoveItem(item);
    }

    public void EquipItem(ItemBehaviour item){
        item.Equipable = false;
        RemoveItem(item);
        item.SetActive(true);
    }

    private void SpawnIcon(ItemBehaviour item, int slotIndex){
        GameObject prefab = item.data.icon;
        //"Spawning icon for {item.ItemName} in slot {slotIndex+1}");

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
}
