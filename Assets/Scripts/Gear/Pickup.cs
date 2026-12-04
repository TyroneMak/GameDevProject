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
    public ItemMarker item;
    public string itemID;

    void Start()
    {
        playerInfo = PlayerInformation.instance;
        
        foreach (var i in playerInfo.gameObject.GetComponents<ItemMarker>()){
            if (i.ItemName == itemID){ // i == item
                item = i;
                break;
            }
        }
        // no gear found, destroy to prevent errors
        if (item == null){
            //Debug.LogError("Item not found in player inventory: " + itemID);
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && !item.Picked){
            if (playerInfo.AddItem(item)){
                Destroy(gameObject);
            }
        }
    }
}
