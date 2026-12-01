using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// marker for items for inventory
public interface ItemMarker
{
    //
    GameObject Icon {get; set;}
    bool Consumable {get;}
    bool Equipable {get; set;} // for equipables 
    bool Picked {get; set;}
    string ItemName {get;}

    void SetActive(bool active);
    void RemoveFromInv();
}
