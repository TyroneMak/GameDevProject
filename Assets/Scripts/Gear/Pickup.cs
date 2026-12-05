using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// when the player walks into it, the item goes into their hotbar, gets equipped, gets deleted
/// can be used as a template to pick up different gear
/// </summary>
public class Pickup : MonoBehaviour
{
    private PlayerInformation playerInfo;
    private InventoryNew inv;
    public ItemData item;
    private ItemBehaviour behaviour;

    void Start()
    {
        playerInfo = PlayerInformation.instance;
        
        foreach (var i in playerInfo.gameObject.GetComponents<ItemBehaviour>()){
            if (i.data == item){ // i == item
                behaviour = i;
                break;
            }
        }
        // no gear found, destroy to prevent errors
        if (behaviour == null){
            //Debug.LogError("Item not found in player inventory: " + itemID);
            Destroy(gameObject);
        }
        inv = playerInfo.gameObject.GetComponent<InventoryNew>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && !behaviour.Picked){
            if (inv.AddItem(behaviour)){
                Destroy(gameObject);
            }
        }
    }
}
