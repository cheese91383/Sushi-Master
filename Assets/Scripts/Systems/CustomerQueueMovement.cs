using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Customer))]
internal sealed class CustomerQueueMovement : MonoBehaviour
{
    private readonly Queue<Vector3> waypoints = new();
    private Customer customer;
    private Transform destination;

    public bool HasArrived => destination != null && waypoints.Count == 0
        && (transform.position - destination.position).sqrMagnitude < 0.0001f;

    private void Awake()
    {
        customer = GetComponent<Customer>();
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
            return;

        Vector3 position = transform.position;
        var nextPoint = waypoints.Count > 0 ? waypoints.Peek() : destination.position;
        var travel = nextPoint - position;
        var horizontal = Vector3.ProjectOnPlane(travel, Vector3.up);
        var heading = horizontal.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(horizontal)
            : destination.rotation;

        transform.rotation = Quaternion.RotateTowards(transform.rotation, heading, 540f * Time.deltaTime);
        transform.position = Vector3.MoveTowards(position, nextPoint, customer.moveSpeed * Time.deltaTime);
        if (waypoints.Count > 0 && transform.position == nextPoint)
            waypoints.Dequeue();
    }
}
