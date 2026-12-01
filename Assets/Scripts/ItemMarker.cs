using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// marker for items for inventory
public interface ItemMarker
{
    //
    Texture texure {get;}
    bool consumable {get;}
    bool equipable {get; set;} // for equipables 
    bool picked {get; set;}
    string icon {get;}
    string itemName {get;}

    void SetActive(bool active);
    void RemoveFromInv();
}
