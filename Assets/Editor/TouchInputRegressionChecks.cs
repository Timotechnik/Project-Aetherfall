using Aetherfall.Player;
using Aetherfall.UI;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    public static class TouchInputRegressionChecks
    {
        [MenuItem("Aetherfall/8. Touch-Steuerung prüfen")]
        public static void Run()
        {
            GamepadMenuNavigationRegressionChecks.Run();
            Require(!TouchControlRouting.SelectController(true,true,true,true,true), "Touch übernimmt bei verbundenem Controller");
            Require(TouchControlRouting.SelectController(true,false,true,true,false), "Controlleraktivität übernimmt");
            Require(TouchControlRouting.SelectController(true,false,true,false,true), "Controller bleibt im Leerlauf aktiv");
            Require(!TouchControlRouting.SelectController(true,false,true,false,false), "Touch bleibt im Leerlauf aktiv");
            Require(!TouchControlRouting.SelectController(true,false,false,true,true), "Controllertrennung");
            Require(TouchControlRouting.SelectController(false,true,true,true,false), "Desktopcontroller ignoriert Touch");

            var roles = new TouchRoleMap();
            roles.Set(11,-2);
            roles.Set(27,0);
            Require(roles.Count==2&&roles.TryGetRole(11,out int movement)&&movement==-2&&
                roles.TryGetRole(27,out int action)&&action==0, "Gleichzeitige Touch-Finger");
            roles.Remove(11);
            Require(roles.Count==1&&roles.TryGetRole(27,out action)&&action==0, "Unabhängiges Ende eines Fingers");

            var actions=new TouchActionState();
            for(int role=0;role<12;role++)TouchControlRouting.ApplyButton(ref actions,role,true,true);
            Require(actions.Fire&&actions.FirePressed&&actions.Glove&&actions.Reload&&actions.Interact&&
                actions.Boost&&actions.Jump&&actions.SwitchWeapon&&actions.Pause&&actions.Datapad&&
                actions.Aim&&actions.Crouch&&actions.Melee&&actions.Handbrake, "Alle zwölf Touch-Aktionsbindungen");
            var heldActions=new TouchActionState();
            TouchControlRouting.ApplyButton(ref heldActions,0,true,false);
            TouchControlRouting.ApplyButton(ref heldActions,5,true,false);
            TouchControlRouting.ApplyButton(ref heldActions,9,true,false);
            Require(heldActions.Fire&&!heldActions.FirePressed&&heldActions.Boost&&heldActions.Aim,
                "Gedrückte Feuer-, Sprint- und Zieltasten");

            var gameplay=TouchControlRouting.CalculateLayout(new Rect(0,40,1080,2300),1080,2400,12);
            var fingers=new TouchRoleMap();
            var frame=new TouchFrameInput();
            Vector2 stickPoint=gameplay.MovementArea.center+Vector2.right*gameplay.MovementArea.width*.35f;
            Vector2 cameraPoint=new Vector2(540,1200);
            Vector2 firePoint=gameplay.Buttons[0].center;
            TouchControlRouting.ProcessTouch(fingers,ref frame,101,stickPoint,Vector2.zero,true,false,
                gameplay.MovementArea,gameplay.Buttons);
            TouchControlRouting.ProcessTouch(fingers,ref frame,202,cameraPoint,new Vector2(5,-6),true,false,
                gameplay.MovementArea,gameplay.Buttons);
            TouchControlRouting.ProcessTouch(fingers,ref frame,303,firePoint,Vector2.zero,true,false,
                gameplay.MovementArea,gameplay.Buttons);
            Require(fingers.Count==3&&Mathf.Abs(frame.Move.x-1f)<.01f&&frame.Actions.Fire&&
                frame.Actions.FirePressed&&Mathf.Abs(frame.Look.x-.6f)<.001f&&Mathf.Abs(frame.Look.y+.72f)<.001f,
                "Gleichzeitige Bewegung, Kamerawischen und Feuer");
            var heldFrame=new TouchFrameInput();
            TouchControlRouting.ProcessTouch(fingers,ref heldFrame,101,stickPoint,Vector2.zero,false,false,
                gameplay.MovementArea,gameplay.Buttons);
            TouchControlRouting.ProcessTouch(fingers,ref heldFrame,202,cameraPoint,Vector2.zero,false,false,
                gameplay.MovementArea,gameplay.Buttons);
            TouchControlRouting.ProcessTouch(fingers,ref heldFrame,303,firePoint,Vector2.zero,false,false,
                gameplay.MovementArea,gameplay.Buttons);
            Require(heldFrame.Move.x>.99f&&heldFrame.Actions.Fire&&!heldFrame.Actions.FirePressed,
                "Mehrfinger-Halten über mehrere Frames");
            TouchControlRouting.ProcessTouch(fingers,ref heldFrame,101,stickPoint,Vector2.zero,false,true,
                gameplay.MovementArea,gameplay.Buttons);
            Require(fingers.Count==2&&fingers.TryGetRole(303,out action)&&action==0,
                "Beenden einer Eingabe lässt weitere Finger aktiv");

            VerifyLayout(1080,2400,new Rect(0,40,1080,2300));
            VerifyLayout(2400,1080,new Rect(45,0,2310,1040));
            VerifyLayout(720,1280,new Rect(0,28,720,1224));
            VerifyLayout(320,240,new Rect(8,8,304,224));
            Debug.Log("Aetherfall TOUCH INPUT PASS · Moduswechsel, Mehrfingerrollen und 4 Safe-Area-Layouts");
        }

        private static void VerifyLayout(int width,int height,Rect safeArea)
        {
            var layout=TouchControlRouting.CalculateLayout(safeArea,width,height,12);
            Rect guiSafe=Rect.MinMaxRect(safeArea.xMin,height-safeArea.yMax,
                safeArea.xMax,height-safeArea.yMin);
            Require(layout.Buttons.Length==12&&Inside(guiSafe,layout.MovementArea),$"Joystick Safe Area {width}x{height}");
            for(int i=0;i<layout.Buttons.Length;i++)
            {
                Require(Inside(guiSafe,layout.Buttons[i]),$"Touch-Taste {i} Safe Area {width}x{height}");
                Require(TouchControlRouting.ResolveRole(layout.Buttons[i].center,layout.MovementArea,layout.Buttons)==i,
                    $"Touch-Taste {i} Zuordnung {width}x{height}");
            }
            Require(TouchControlRouting.ResolveRole(layout.MovementArea.center,layout.MovementArea,layout.Buttons)==-2,
                $"Joystick-Zuordnung {width}x{height}");
            Require(TouchControlRouting.ResolveRole(new Vector2(width*.5f,height*.5f),new Rect(-2,-2,1,1),layout.Buttons)==-1,
                $"Kamerawisch-Zone {width}x{height}");
        }

        private static bool Inside(Rect outer,Rect inner) =>
            inner.xMin>=outer.xMin-.01f&&inner.yMin>=outer.yMin-.01f&&
            inner.xMax<=outer.xMax+.01f&&inner.yMax<=outer.yMax+.01f;

        private static void Require(bool condition,string action)
        {
            if(!condition)throw new System.InvalidOperationException("Touch-Steuerung: "+action);
        }
    }
}