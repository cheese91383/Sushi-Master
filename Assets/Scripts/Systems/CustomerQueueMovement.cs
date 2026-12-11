using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Customer))]
internal sealed class CustomerQueueMovement : MonoBehaviour
{
    private static readonly int Walking = Animator.StringToHash("Walking");
    private readonly Queue<Vector3> waypoints = new();
    private Customer customer;
    private Animator walkingAnimator;
    private Transform destination;

    public bool HasArrived => destination != null && waypoints.Count == 0
        && (transform.position - destination.position).sqrMagnitude < 0.0001f;

    private void Awake()
    {
        customer = GetComponent<Customer>();
        var animator = GetComponentInChildren<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash != Walking || parameter.type != AnimatorControllerParameterType.Bool)
                continue;

            // Waypoints drive the customer's position and rotation.
            animator.applyRootMotion = false;
            walkingAnimator = animator;
            break;
        }
    }

    private void OnDisable()
    {
        SetWalking(false);
    }

    public void FollowRoute(Transform target, params Vector3[] via)
    {
        waypoints.Clear();
        foreach (var point in via)
            waypoints.Enqueue(point);

        destination = target;
    }

    public void SetQueueSpot(Transform target)
    {
        destination = target;
    }

    private void Update()
    {
        if (destination == null)
        {
            SetWalking(false);
            return;
        }

        Vector3 position = transform.position;
        var nextPoint = waypoints.Count > 0 ? waypoints.Peek() : destination.position;
        var travel = nextPoint - position;
        var horizontal = Vector3.ProjectOnPlane(travel, Vector3.up);
        var heading = horizontal.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(horizontal)
            : destination.rotation;

        transform.rotation = Quaternion.RotateTowards(transform.rotation, heading, 540f * Time.deltaTime);
        Vector3 nextPosition = Vector3.MoveTowards(position, nextPoint, customer.moveSpeed * Time.deltaTime);
        transform.position = nextPosition;
        SetWalking(nextPosition != position);

        if (waypoints.Count > 0 && nextPosition == nextPoint)
            waypoints.Dequeue();
    }

    private void SetWalking(bool walking)
    {
        if (walkingAnimator != null)
            walkingAnimator.SetBool(Walking, walking);
    }
}
