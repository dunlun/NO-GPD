using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

#if ARYX
[BepInDependency("AryxWeaponryExpansion", BepInDependency.DependencyFlags.HardDependency)]
#endif
#if CNO
[BepInDependency("com.cnoevil.nuclearoption.overhaul", BepInDependency.DependencyFlags.HardDependency)]
#endif
[BepInPlugin("local.no.gpd", "Ground Point Designator", "0.1.1")]
public sealed class GroundPointDesignator : BaseUnityPlugin
{
    readonly Points<GlobalPosition> points = new Points<GlobalPosition>();
    ConfigEntry<KeyCode> place, cycle, remove;
    Aircraft aircraft;
    string notice;
    float expiry;

    void Awake()
    {
        Logger.LogInfo("NO-GPD profile: " + Profile.Name);
        place = Config.Bind("Keys", "Place", KeyCode.G, "Shift to append, otherwise replace.");
        cycle = Config.Bind("Keys", "Cycle", KeyCode.RightBracket, "Select next point.");
        remove = Config.Bind("Keys", "Remove", KeyCode.Backspace, "Ctrl to clear all.");
    }

    Camera Cockpit()
    {
        var manager = CameraStateManager.i;
        return manager && manager.currentState == manager.cockpitState &&
            manager.followingUnit == aircraft ? manager.mainCamera : null;
    }

    void LateUpdate()
    {
        Aircraft current;
        if (!GameManager.GetLocalAircraft(out current) || !current || current.disabled)
            current = null;
        if (!ReferenceEquals(current, aircraft))
        {
            points.Clear();
            notice = null;
            aircraft = current;
        }
        if (!aircraft || !DynamicMap.i || Time.timeScale <= 0 ||
            (!DynamicMap.mapMaximized && !Cockpit())) return;
        if (UnityEngine.EventSystems.EventSystem.current &&
            UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject)
        {
            var selected = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
            if (selected.GetComponentInParent<UnityEngine.UI.InputField>() ||
                selected.GetComponentInParent<TMPro.TMP_InputField>()) return;
        }
        if (Input.GetKeyDown(remove.Value))
        {
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) points.Clear();
            else points.RemoveActive();
        }
        else if (Input.GetKeyDown(cycle.Value)) points.Next();
        else if (Input.GetKeyDown(place.Value))
        {
            GlobalPosition point;
            if (!Pick(out point))
            {
                notice = "GPD: No ground point";
                expiry = Time.unscaledTime + 2;
                return;
            }
            notice = null;
            points.Place(point, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        }
    }

    bool Pick(out GlobalPosition point)
    {
        point = default(GlobalPosition);
        RaycastHit hit;
        if (DynamicMap.mapMaximized)
        {
            GlobalPosition cursor;
            if (!DynamicMap.i.TryGetCursorCoordinates(out cursor) ||
                !PathfindingAgent.RaycastTerrain(cursor, out hit)) return false;
        }
        else
        {
            Camera cam = Cockpit();
            if (!cam || !Physics.Raycast(cam.ViewportPointToRay(new Vector3(.5f,.5f,0)),
                out hit, Mathf.Infinity, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore)) return false;
        }
        point = hit.point.ToGlobalPosition();
        return true;
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !aircraft || !DynamicMap.i) return;
        var map = DynamicMap.i;
        Camera cam = Cockpit();
        if (DynamicMap.mapMaximized ? (!map.mapImage || map.mapDimension <= 0) : !cam) return;
        Color old = GUI.color;
        GUI.color = Color.cyan;
        if (notice != null && Time.unscaledTime < expiry)
            GUI.Box(new Rect(20, 70, 180, 26), notice);
        for (int i = 0; i < points.Count; i++)
        {
            GlobalPosition p = points[i];
            Vector3 screen;
            if (DynamicMap.mapMaximized)
            {
                // Inverse of DynamicMap.GetCursorCoordinates, including zoom and pan.
                Transform image = map.mapImage.transform;
                screen = image.position + new Vector3(p.x, p.z, 0) *
                    (900f * image.lossyScale.x / map.mapDimension);
            }
            else
            {
                screen = cam.WorldToScreenPoint(p.ToLocalPosition());
                if (screen.z <= 0) continue;
            }
            GUI.color = points.Active == i ? Color.yellow : Color.cyan;
            float y = Screen.height - screen.y;
            GUI.DrawTexture(new Rect(screen.x-5,y-1,10,2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(screen.x-1,y-5,2,10), Texture2D.whiteTexture);
            GUI.Box(new Rect(screen.x+7,y-11,44,22), "G" + (i+1).ToString("00"));
        }
        GUI.color = old;
    }
}
