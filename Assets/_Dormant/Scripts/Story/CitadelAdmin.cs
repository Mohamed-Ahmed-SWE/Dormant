using UnityEngine;
using UnityEngine.InputSystem;

namespace Dormant.Story
{
    // Only attached when the First Nightmare director is running.
    [DefaultExecutionOrder(900)]
    public sealed class CitadelAdmin : MonoBehaviour
    {
        static readonly string[] Ids = { "a1-march", "a2-attack", "a3-refuge", "a7-king" };
        static readonly string[] Titles = { "The chained march", "Caravan and mountain road", "Terrace and summit stairs", "Mountain King" };
        StoryDirector d;
        bool open, shield, visible;
        CursorLockMode mode;
        float scale;
        void Awake()
        {
            d = GetComponent<StoryDirector>();
            if (!(Application.isEditor || Debug.isDebugBuild)) enabled = false;      // demo tool: never in a release build
        }
        void LateUpdate()
        {
            if (!d || !d.PlayerHealth || d.PlayerHealth.IsDead || (Dormant.Core.GameSession.Current != null && Dormant.Core.GameSession.Current.firstNightmareCleared))
            { Close(); return; }
            if (shield) d.PlayerHealth.SetInvulnerable(0.25f);
            var k = Keyboard.current;
            if (k != null && k.f9Key.wasPressedThisFrame)
            {
                if (open) { Close(); return; }
                if (Time.timeScale <= 0 || GameplayManager.IsPaused) return;
                mode = Cursor.lockState; visible = Cursor.visible; scale = Time.timeScale;
                open = true;
            }
            if (!open) return;
            Time.timeScale = 0;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (k != null && k.digit0Key.wasPressedThisFrame) { Demo(); return; }
            if (k != null)
                for (int i = 0; i < Ids.Length; i++)
                    if (k[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) { Go(i); return; }
        }
        void OnDisable() => Close();
        void Close()
        {
            if (!open) return;
            open = false;
            Time.timeScale = scale;
            Cursor.lockState = mode; Cursor.visible = visible;
        }
        void Go(int i)
        {
            Close();
            Time.timeScale = 1;
            d.PlayerHealth.ResetHealth();
            d.PlayerHealth.SetInvulnerable(2);
            if (i == 3) StoryFlags.SetInt("king-deaths",0);
            d.Jump(Ids[i]);
        }
        void OnGUI()
        {
            if (!open) return;
            GUI.depth = -1000;
            float z = Mathf.Min(Screen.height / 400f, Screen.width / 510f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width/2f - 230*z, Screen.height/2f - 180*z,0),Quaternion.identity,Vector3.one*z);
            GUI.color = new Color(.035f,.065f,.11f,.98f);
            GUI.DrawTexture(new Rect(0,0,460,360), Texture2D.whiteTexture);
            GUI.color = new Color(.57f,.86f,1);
            GUI.Label(new Rect(22,14,420,34),"FROZEN CITADEL    /    ADMIN",new GUIStyle(GUI.skin.label){fontSize=22,fontStyle=FontStyle.Bold});
            GUI.color = Color.white;
            GUI.Label(new Rect(22,49,420,24),"Act "+d.CurrentAct+"     HP "+d.PlayerHealth.Current+"/"+d.PlayerHealth.Max+"     •     Jumping changes your checkpoint");
            var style = new GUIStyle(GUI.skin.button){fontSize=16,alignment=TextAnchor.MiddleLeft};
            for(int i=0;i<Ids.Length;i++)
            {
                GUI.color = d.CurrentAct==i+1 ? Color.cyan : Color.white;
                if(GUI.Button(new Rect(22,80+i*41,416,36),"    "+(i+1)+"      "+Titles[i],style)) Go(i);
            }
            GUI.color = Color.white;
            if(GUI.Button(new Rect(22,257,202,36),"Heal")) d.PlayerHealth.Heal(d.PlayerHealth.Max);
            if(GUI.Button(new Rect(234,257,204,36),"Invulnerability   "+(shield?"ON":"OFF"))) shield=!shield;
            if(GUI.Button(new Rect(22,305,202,36),"Resume     [ F9 ]")) Close();
            if (GUI.Button(new Rect(234,305,204,36),"Fight practice    [ 0 ]")) Demo();
            GUI.matrix = old;
        }
        void Demo() => Go(1);
    }
}