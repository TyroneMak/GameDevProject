using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.GlobalIllumination;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public static PlayerController instance;
    private PlayerInformation playerinfo;

    public InputActionReference playerMove, playerSprint, playerJump;
    public InputActionReference playerLook;
    public InputActionReference playerInteract, playerAction;

    public Camera viewCam;
    public Rigidbody theRB;

    private Vector2 mouseInput;
    public float mouseSensitivity = 0.1f;
    private float moveSpeed;
    public float walkSpeed = 3f, sprintSpeed = 5f;

    public float range = 2.5f, maxMass = 0.15f; // % in decimal * their own mass
    public bool holding;
    public float swayMultiplier = 1.5f, throwMultiplier = 5f;
    private GameObject heldObject;
    private Quaternion pickedRotation;
    private float pushResistance, pushMultiplier, pushTimer, pushTimerMax;

    private bool jumpPressed;
    public bool isGrounded, usedStamina;
    private float absMin;

    private float lastSprint;
    public float sprintTickRate = 0.2f;

    public float jumpVelocity = 15f;
    public float staminaSprint = 1f, staminaJump = 3f, oxygenJump = 1f;

    public float terminalVelocity = 50f;

    void Awake()
    {
        instance = this;
    }

    // Start is called before the first frame update
    void Start()
    {
        isGrounded = false;
        usedStamina = false;
        absMin = 0.01f;
        lastSprint = 0f;
        maxMass *= theRB.mass; 
        playerinfo = PlayerInformation.instance;
        holding = false;
        theRB.maxDepenetrationVelocity = 2f;
        pushResistance = maxMass/100f;
        pushMultiplier = 1f;
        pushTimerMax = sprintSpeed / 25f;
        pushTimer = pushTimerMax;
    }

    // Update is called once per frame
    void Update()
    {
        Sprint();

        //player view
        mouseInput = new Vector2(playerLook.action.ReadValue<Vector2>().x, playerLook.action.ReadValue<Vector2>().y) * mouseSensitivity;
        transform.rotation = Quaternion.Euler(transform.rotation.eulerAngles.x, transform.rotation.eulerAngles.y + mouseInput.x, transform.rotation.eulerAngles.z);
        viewCam.transform.localRotation = Quaternion.Euler(viewCam.transform.localRotation.eulerAngles + new Vector3(-mouseInput.y, 0f, 0f)); 

        //Debug.Log(theRB.velocity.y);

        if (playerJump.action.WasPressedThisFrame()){
            jumpPressed = true;
        }
        if (!isGrounded){
            usedStamina = true;
        }

        // for interact raycast used 
        // if distance < reach && tag == interactable && interactable object mass < Maxlift && interact.action.waspressedthisframe
            // player can interact
        // else 
            // player can only push 
        if (holding && playerAction.action.WasPressedThisFrame()){
            //Debug.Log("throw");
            ObjectDrop(false);
        }
        else if (playerInteract.action.WasPressedThisFrame()){
            //Debug.Log("pick");
            Interact(); // if object mass > x player can push and pull but cant lift (need gear???)
        }
        ObjectHold();

        Terminal();
    }

    // fixed rate (50 per sec) 
    // for physics so isnt tied to framerate (e.g. fallout 4)
    void FixedUpdate()
    {
        pushTimer -= Time.fixedDeltaTime;
        if (pushTimer <= 0){
            pushMultiplier = 1f;
        }

        //player movement
        Vector2 move = playerMove.action.ReadValue<Vector2>();
        Vector3 direction = moveSpeed * pushMultiplier * (transform.forward * move.y + transform.right * move.x);
        Vector3 tempMove = theRB.velocity; 
        tempMove.x = direction.x;
        tempMove.z = direction.z;
        theRB.velocity = tempMove;

        Jump();
        //isGrounded = false;
    }

    public void Sprint(){
        if (!playerSprint.action.IsPressed()){
            if (moveSpeed != walkSpeed){
                moveSpeed = walkSpeed;
                lastSprint = 0f;
                usedStamina = false;
            }
            //usedStamina = false;
            return;
        }

        bool sprinting = Mathf.Abs(theRB.velocity.x) > absMin || Mathf.Abs(theRB.velocity.z) > absMin;

        if (sprinting){
            moveSpeed = sprintSpeed;
        }

        lastSprint -= Time.deltaTime;
        if (lastSprint <= 0){
            if (sprinting && playerinfo.StaminaChange(-staminaSprint)){
                lastSprint = sprintTickRate;
                usedStamina = true;
            }
            else{
                usedStamina = false;
                return;
            }
        }
    }

    public void Jump(){
        if (isGrounded){
            if (jumpPressed && playerinfo.StaminaChange(-staminaJump)){
                Vector3 tempJump = theRB.velocity;
                tempJump.y = jumpVelocity;
                theRB.velocity = tempJump;
                isGrounded = false;
                playerinfo.OxygenChange(-oxygenJump);
            }
            else if (Mathf.Abs(theRB.velocity.y) > absMin){
                isGrounded = false;
            }
        }
        else if (Mathf.Abs(theRB.velocity.y) < absMin){
            isGrounded = true;
            usedStamina = false;
        }
        jumpPressed = false;
    }

    private void Interact(){
        if (holding){
            ObjectDrop(true);
        }
        else{
            Ray ray = viewCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, range)){
                if (hit.transform.CompareTag("LooseObject")){ 
                    if (hit.transform.GetComponent<Rigidbody>().mass < maxMass){
                        heldObject = hit.transform.gameObject;
                        holding = true;
                        pickedRotation = Quaternion.Inverse(viewCam.transform.rotation) * heldObject.transform.rotation;
                        hit.transform.GetComponent<Rigidbody>().useGravity = false;
                    }
                    //else{
                    //Debug.Log($"too heavy {hit.transform.GetComponent<Rigidbody>().mass}");
                    // push/pull object
                    //}
                    // pulls obj infront of player to the right
                }
            }
        }
    }

    private void ObjectHold(){
        if (holding && heldObject != null){
            Transform cam = viewCam.transform;
            Vector3 objScale = heldObject.transform.GetComponent<Rigidbody>().transform.localScale;
            float scale = (objScale.x + objScale.y + objScale.z) / 3; 
            heldObject.transform.SetPositionAndRotation(cam.position + 2f * scale * cam.forward + cam.right * 0.5f, viewCam.transform.rotation * pickedRotation);
        }
    }

    public void ObjectDrop(bool drop){
        Rigidbody objRB = heldObject.transform.GetComponent<Rigidbody>();
        objRB.useGravity = true;
        Vector3 objScale = objRB.transform.localScale;
        float scale = (objScale.x + objScale.y + objScale.z) / 3; 
        float damper = 1f/ Mathf.Max(objRB.mass * scale, 1f);

        if (drop){
            Transform cam = viewCam.transform;
            Vector3 camSway = ((cam.right * mouseInput.x) + (cam.up * mouseInput.y)) * swayMultiplier;
            objRB.velocity = (camSway + theRB.velocity) * damper;
        }
        else{
            if (gameObject.GetComponent<GravGun>().enabled){
                damper = 1f;
            }
            objRB.velocity = (throwMultiplier * viewCam.transform.forward + theRB.velocity) * damper;
        }

        heldObject = null;
        holding = false;
    }

    private void Terminal(){ 
        if (theRB.velocity.y < -terminalVelocity && theRB.useGravity){
            theRB.useGravity = false;
            Vector3 v = theRB.velocity;   
            v.y = -terminalVelocity;
            theRB.velocity = v;
        }
    }

    /*void OnCollisionStay(Collision col){
        Rigidbody other = Object(col);

        if (other == null){
            return;
        }

        foreach (var c in col.contacts) {
            if (Mathf.Abs(c.normal.y) <= 0.5f) {
                float factor = 1f / (1f + other.mass * pushResistance);
                pushMultiplier = Mathf.Min(pushMultiplier, factor);
                return;
            }
        }
    }*/

    void OnCollisionEnter(Collision collision)
    {
        //CheckGround(collision);
        Push(collision);
    }

    void OnCollisionStay(Collision collision)
    {
        //CheckGround(collision);
        Push(collision);
    }

    /*void CheckGround(Collision collision)
    {
        //if (!collision.collider.CompareTag("Ground")) return;
        if (theRB.velocity.y > absMin) return;

        for (int i = 0; i < collision.contactCount; i++){
            if (collision.GetContact(i).normal.y > 0.65){
                isGrounded = true;
                return;
            }
        }
    }*/

    void Push(Collision collision)
    {
        Rigidbody other = collision.rigidbody;
        if (other == null || other.isKinematic || !other.CompareTag("LooseObject")){
            return;
        }

        for (int i = 0; i < collision.contactCount; i++){
            if (collision.GetContact(i).normal.y <= 0.5f){
                float factor = 1f / (1f + other.mass * pushResistance);
                pushMultiplier = Mathf.Min(pushMultiplier, factor);
                pushTimer = pushTimerMax;
                return;
            }
        }
    }
}
