using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ItemData : ScriptableObject
{
    public string itemName;
    public GameObject icon;
    public bool consumable;
    public GameObject pickupPrefab;
}
