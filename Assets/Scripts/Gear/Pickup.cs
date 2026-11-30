using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// when the player walks into it, the item goes into their hotbar, gets equipped, gets deleted
/// can be used as a template to pick up different gear
/// </summary>
public class Pickup : MonoBehaviour
{
    private PlayerInformation playerinfo;
    public ItemMarker item;
    private string itemID;
    private bool picked;

    void Start()
    {
        playerinfo = PlayerInformation.instance;
        itemID = gameObject.name;
        
        foreach (var i in playerinfo.gameObject.GetComponents<ItemMarker>()){
            if (i.itemName == itemID){
                item = i;
                break;
            }
        }
        // add search func to player info for finding which items are in the inventory 
    }

    private void OnTriggerEnter(Collider other)
    {
        if (playerinfo.SearchInv(itemID)){
            return;
        }

        if (other.CompareTag("Player") && !picked){
            if (playerinfo.AddItem(item)){
                Destroy(gameObject);
            }
        }
    }
}
