using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerManager : MonoBehaviour
{
    
    PlayerAction playerAction;

    Rigidbody2D rb;
    // Seconds left in the pull-up that a tap starts.
    float pullUpLeft;
    public AudioSource audioSource;
    public Animator animator;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        audioSource = GetComponent<AudioSource>();
        playerAction = new PlayerAction();
        
    }
    private void OnEnable()
    {
       
        playerAction.Player.Enable();
        playerAction.Player.Jump.performed += Jump;
        playerAction.Player.Exit.performed += Exit;
    }

  
    
    private void OnDisable()
    {
        playerAction.Player.Jump.performed -= Jump;
        playerAction.Player.Exit.performed -= Exit;
        playerAction.Player.Disable();
    }
    private void Start()
    {
        animator = GetComponent<Animator>();
        // Gravity is applied below, scaled to the screen; the physics engine's own gravity is not.
        rb.gravityScale = 0f;
        // Smooths the plane's movement between physics steps on 90/120 Hz screens.
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        // Keeps the plane level when it bumps into the grass or an obstacle.
        rb.freezeRotation = true;
        PlaneSound();
    }

    void FixedUpdate()
    {
        GameManager game = GameManager.Instance;
        float scale = GameManager.Scale;

        Vector2 velocity = rb.linearVelocity;
        if (pullUpLeft > 0f)
        {
            // Swing from the fall into the climb over a few physics steps: flipping direction in one step
            // looks like bouncing off the air. The rate reaches full climb from full fall in pullUpTime.
            pullUpLeft -= Time.fixedDeltaTime;
            float rate = (game.jumpSpeed + game.maxFallSpeed) / game.pullUpTime;
            velocity.y = Mathf.MoveTowards(velocity.y, game.jumpSpeed * scale, rate * scale * Time.fixedDeltaTime);
        }
        else
        {
            velocity.y = Mathf.Max(velocity.y - game.gravity * scale * Time.fixedDeltaTime, -game.maxFallSpeed * scale);
        }
        rb.linearVelocity = velocity;
    }

    public void Jump(InputAction.CallbackContext obj)
    {
        if (Time.timeScale == 0)
            return;

        // Every tap gives the same lift, however fast the plane was falling or climbing.
        if (GameManager.Instance.pullUpTime > 0f)
            pullUpLeft = GameManager.Instance.pullUpTime;
        else
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, GameManager.Instance.jumpSpeed * GameManager.Scale);
    }

    public void Exit(InputAction.CallbackContext obj)
    {
        GameManager.Instance.Pause();  
    }
    public void PlaneSound()
    {
        
        if (PlayerPrefs.GetString("PlaneSound")=="ON")
        {
            audioSource.Play(); 
        }
        else
        {
            audioSource.Pause();
        }
    }
}
