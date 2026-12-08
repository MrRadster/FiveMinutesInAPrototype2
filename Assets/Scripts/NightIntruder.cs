using UnityEngine;

// Each stop is a discrete move opportunity. Feet coordinates use the office scene's world space.
public sealed class NightIntruder
{
    public readonly struct Stop
    {
        public readonly string feed;
        public readonly Vector3 feet;
        public Stop(string feed, float x, float z)
        {
            this.feed = feed;
            feet = new Vector3(x, -1.51f, z);
        }
    }

    public static NightIntruder[] Create(OfficeDoorPanel left, OfficeDoorPanel right)
    {
        return new[] {
            new NightIntruder("Bonnie", "toybonnieV2 (1)", left, 24, false,
                new Stop("1B", 1, -16), new Stop("3", 7.8f, -4.5f),
                new Stop("2A", 4.5f, .6f), new Stop("2B", 4.5f, 3.6f), new Stop(null, 3.25f, 5.45f)),
            new NightIntruder("Chica", "T.Chica", right, 33, false,
                new Stop("1B", -2.7f, -17), new Stop("7", -20, -22), new Stop("6", -10, -2),
                new Stop("4A", -4.8f, 1), new Stop(null, -3.85f, 5.15f)),
            new NightIntruder("Freddy", "Toy freddy", right, 47, true,
                new Stop("1B", 2.4f, -16.5f), new Stop("4A", -4.6f, 2.8f),
                new Stop("4B", -4.6f, 3.9f), new Stop(null, -4f, 5.95f))
        };
    }

    public string Name { get; }
    readonly Transform actor;
    readonly OfficeDoorPanel door;
    readonly Stop[] route;
    readonly Vector3 home, pivotOffset;
    readonly Quaternion homeRotation;
    readonly bool persistent;
    int phase = -1;
    float remaining, observed;

    NightIntruder(string name, string root, OfficeDoorPanel door, float delay, bool persistent, params Stop[] route)
    {
        Name = name;
        actor = GameObject.Find(root).transform;
        home = actor.position;
        homeRotation = actor.rotation;
        var renderers = actor.GetComponentsInChildren<Renderer>();
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) if (renderer.enabled) bounds.Encapsulate(renderer.bounds);
        pivotOffset = home - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        this.door = door;
        this.persistent = persistent;
        this.route = route;
        remaining = delay;
    }

    // Returns true when this character enters the office.
    public bool Tick(float dt, string watchedFeed)
    {
        if (phase == route.Length - 1)
        {
            if (persistent && door.IsClosed) { remaining = 1.5f; return false; }
            remaining -= dt;
            if (remaining > 0) return false;
            if (!door.IsClosed) return true;
            MoveTo(-1);
            return false;
        }

        if (persistent && phase >= 0 && watchedFeed == route[phase].feed)
        {
            observed += dt;
            if (observed >= 3f) MoveTo(phase - 1);
            return false;
        }
        observed = 0;
        remaining -= dt;
        if (remaining <= 0) MoveTo(phase + 1);
        return false;
    }

    void MoveTo(int next)
    {
        phase = next;
        observed = 0;
        remaining = Random.Range(13f, 23f);
        if (phase < 0) { actor.SetPositionAndRotation(home, homeRotation); return; }
        var stop = route[phase];
        actor.position = stop.feet + pivotOffset;
        if (phase == route.Length - 1)
        {
            actor.rotation = Quaternion.Euler(0, stop.feet.x > 0 ? -90 : 90, 0) * homeRotation;
            remaining = persistent ? 2.5f : Random.Range(3.5f, 5.5f);
        }
        else actor.rotation = homeRotation;
    }
}
