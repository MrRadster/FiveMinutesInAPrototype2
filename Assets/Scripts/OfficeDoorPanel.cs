using UnityEngine;

public sealed class OfficeDoorPanel : MonoBehaviour
{
    Renderer panel;
    Transform shutter;
    Vector3 closed, open;
    Light hallway;
    bool closing;
    public bool IsClosed => closing && Vector3.Distance(shutter.position, closed) < .04f;

    public static OfficeDoorPanel Install(Renderer plate, Renderer door)
    {
        var control = plate.gameObject.AddComponent<OfficeDoorPanel>();
        control.panel = plate;
        control.shutter = door.transform;
        control.closed = door.transform.position;
        control.open = control.closed + Vector3.up * (door.bounds.size.y + .05f);
        control.shutter.position = control.open;
        var lamp = new GameObject("Hallway light");
        lamp.transform.SetParent(plate.transform, true);
        lamp.transform.position = door.bounds.center + new Vector3(Mathf.Sign(door.bounds.center.x)*1.3f, 1.25f, 0);
        control.hallway = lamp.AddComponent<Light>();
        control.hallway.color = new Color(1f,.89f,.68f);
        control.hallway.range = 6f;
        control.hallway.intensity = 4f;
        control.hallway.shadows = LightShadows.Soft;
        control.hallway.enabled = false;
        return control;
    }

    public bool Hit(Ray pointer, out bool upper)
    {
        var bounds = panel.bounds;
        upper = false;
        if (!bounds.IntersectRay(pointer, out float distance) || distance > 4f) return false;
        upper = pointer.GetPoint(distance).y >= bounds.center.y;
        return true;
    }

    public void Press(bool upper)
    {
        if (upper) closing = !closing;
        else hallway.enabled = !hallway.enabled;
    }

    void Update()
    {
        shutter.position = Vector3.MoveTowards(shutter.position, closing ? closed : open, 6f * Time.deltaTime);
    }
}

