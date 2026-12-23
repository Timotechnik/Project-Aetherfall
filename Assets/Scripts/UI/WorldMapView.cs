using System.Linq;
using Aetherfall.Campaign;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherfall.UI
{
    internal sealed class WorldMapView
    {
        private int chapter;
        private readonly GamepadMenuNavigation controllerNavigation = new GamepadMenuNavigation();
        private System.Collections.Generic.List<Vector3> trail=new System.Collections.Generic.List<Vector3>();
        private int returnIndex=-1;
        private bool returning;
        private Aetherfall.Core.SaveData trailSave;
        private int trailScene=-1;
        private bool underCover;
        private int coverVotes;
        private int pendingEntrance=-1;
        private readonly RaycastHit[] coverHits=new RaycastHit[16];
        private bool HasOverhead(Vector3 origin,Transform player)
        {
            int count=Physics.RaycastNonAlloc(origin,Vector3.up,coverHits,20f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
                if(coverHits[i].collider&&!coverHits[i].collider.transform.IsChildOf(player)&&coverHits[i].collider.attachedRigidbody==null)return true;
            return false;
        }
        private int entranceIndex=-1;
        private float nextCoverCheck;
        private int returnStopIndex;
        private readonly System.Collections.Generic.List<Vector3> exitRoute=new System.Collections.Generic.List<Vector3>();
        private int exitRouteIndex;
        private bool alternativeReturn;
        private bool ClearWalk(Vector3 a,Vector3 b)
        {
            var player=PlayerController.Instance;
            if(!player||Mathf.Abs(a.y-b.y)>1.2f)return false;
            Vector3 delta=b-a;
            float distance=delta.magnitude;
            if(distance<.1f)return true;
            int samples=Mathf.CeilToInt(distance/.6f);
            float previousGround=0f;
            for(int i=0;i<=samples;i++)
            {
                Vector3 p=Vector3.Lerp(a,b,(float)i/samples);
                if(!TryGround(p+Vector3.up*.4f,3f,player.transform,out var hit))return false;
                if(i>0&&Mathf.Abs(hit.point.y-previousGround)>.45f)return false;
                previousGround=hit.point.y;
                int count=Physics.OverlapCapsuleNonAlloc(hit.point+Vector3.up*.4f,hit.point+Vector3.up*1.5f,.28f,walkHits,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if(count>=walkHits.Length)return false;
                for(int j=0;j<count;j++)if(walkHits[j]&&!walkHits[j].transform.IsChildOf(player.transform))return false;
            }
            return true;
        }
        private readonly Collider[] walkHits=new Collider[24];
        private System.Collections.Generic.List<Vector3> observedExits=new System.Collections.Generic.List<Vector3>();
        private void RememberExit(Vector3 position)
        {
            if(observedExits.Exists(p=>(p-position).sqrMagnitude<9f))return;
            if(observedExits.Count>=128)observedExits.RemoveAt(0);
            observedExits.Add(position);
        }
        private bool TryNearbyExit(Vector3 position,out Vector3 target)
        {
            target=Vector3.zero;float best=64f;bool found=false;
            var player=PlayerController.Instance;if(!player)return false;
            foreach(var exit in observedExits)
            {
                float distance=(exit-position).sqrMagnitude;
                if(distance>=best||HasOverhead(exit+Vector3.up*.5f,player.transform)||!ClearWalk(position,exit))continue;
                best=distance;target=exit;found=true;
            }
            return found;
        }
        private bool TryExploredRoute(Vector3 position)
        {
            var player=PlayerController.Instance;
            if(!player||!TryGround(position+Vector3.up*.3f,4f,player.transform,out var ground))return false;
            float offset=position.y-ground.point.y;
            Vector3 start=CellKey(ground.point);
            var queue=new System.Collections.Generic.Queue<Vector3>();
            var parent=new System.Collections.Generic.Dictionary<Vector3,Vector3>();
            if(!ClearWalk(position,start+Vector3.up*offset))return false;
            queue.Enqueue(start);parent[start]=start;
            Vector3[] directions={Vector3.right*1.5f,Vector3.left*1.5f,Vector3.forward*1.5f,Vector3.back*1.5f};
            int budget=512;
            while(queue.Count>0&&budget-->0)
            {
                Vector3 node=queue.Dequeue(),world=node+Vector3.up*offset;
                foreach(var exit in observedExits)
                {
                    if((exit-world).sqrMagnitude>9f||HasOverhead(exit+Vector3.up*.5f,player.transform)||!ClearWalk(world,exit))continue;
                    var route=new System.Collections.Generic.List<Vector3>{exit};
                    while(node!=start){route.Add(node+Vector3.up*offset);node=parent[node];}
                    route.Reverse();exitRoute.Add(start+Vector3.up*offset);exitRoute.AddRange(route);return true;
                }
                foreach(var direction in directions)
                for(int dy=-1;dy<=1;dy++)
                {
                    Vector3 next=node+direction+Vector3.up*dy;
                    if(parent.ContainsKey(next)||!explored.Contains(next))continue;
                    if(!ClearWalk(world,next+Vector3.up*offset))continue;
                    parent[next]=node;queue.Enqueue(next);
                }
            }
            return false;
        }

        private bool BuildAlternativeRoute(Vector3 position)
        {
            exitRoute.Clear();exitRouteIndex=0;
            if(TryNearbyExit(position,out var nearby)){exitRoute.Add(nearby);return true;}
            if(TryExploredRoute(position))return true;
            if(entranceIndex<0)return false;
            // Only shortcut along previously traversed waypoints, never through unknown geometry.
            int cursor=trail.Count-1;
            Vector3 from=position;
            while(cursor>=entranceIndex)
            {
                int next=cursor;
                for(int candidate=Mathf.Max(entranceIndex,cursor-20);candidate<cursor;candidate++)
                    if((trail[candidate]-from).sqrMagnitude<=64f&&ClearWalk(from,trail[candidate])){next=candidate;break;}
                exitRoute.Add(trail[next]);from=trail[next];cursor=next-1;
            }
            return exitRoute.Count>0;
        }
        private float nextExplore;
        private int exploreRevision,cachedRevision=-1;
        private readonly RaycastHit[] groundHits=new RaycastHit[16];
        private bool TryGround(Vector3 origin,float distance,Transform player,out RaycastHit best)
        {
            best=default;float nearest=float.PositiveInfinity;
            int count=Physics.RaycastNonAlloc(origin,Vector3.down,groundHits,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){var h=groundHits[i];if(!h.collider||h.collider.transform.IsChildOf(player)||h.collider.attachedRigidbody!=null||h.normal.y<.65f||h.distance>=nearest)continue;best=h;nearest=h.distance;}
            return nearest<float.PositiveInfinity;
        }
        private void ExploreNearby(Vector3 position,Transform player)
        {
            if(Time.unscaledTime<nextExplore)return;
            nextExplore=Time.unscaledTime+.6f;
            if(!TryGround(position+Vector3.up*.3f,4f,player,out var ground))return;
            RememberCell(ground.point);
            for(int z=-4;z<=4;z++)for(int x=-4;x<=4;x++)
            {
                if(x*x+z*z>16)continue;
                var origin=ground.point+new Vector3(x*1.5f,1.3f,z*1.5f);
                if(!TryGround(origin,2.6f,player,out var hit))continue;
                if(Physics.CheckCapsule(hit.point+Vector3.up*.4f,hit.point+Vector3.up*1.6f,.28f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                if(!Physics.Linecast(ground.point+Vector3.up*1.2f,hit.point+Vector3.up*1.2f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))RememberCell(hit.point);
            }
        }
        internal void RecordPosition()
        {
            var player=PlayerController.Instance;
            if(!player)return;
            var game=Aetherfall.Core.GameManager.Instance;
            if(!game||!game.HasStarted||game.CurrentSave==null)return;
            var state=game.CurrentSave;
            int scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if(scene!=trailScene||!object.ReferenceEquals(state,trailSave))
            {
                trail=new System.Collections.Generic.List<Vector3>(state.mapTrail??new System.Collections.Generic.List<Vector3>());trailScene=scene;trailSave=state;
                entranceIndex=state.mapEntrance>=0&&state.mapEntrance<trail.Count?state.mapEntrance:-1;
                state.exploredMapCells ??= new System.Collections.Generic.List<Vector3>();
                explored.Clear();foreach(var cell in state.exploredMapCells)explored.Add(cell);
                exploreRevision++;nextExplore=0f;
                state.mapKnownExits ??= new System.Collections.Generic.List<Vector3>();
                observedExits=new System.Collections.Generic.List<Vector3>(state.mapKnownExits);
                underCover=entranceIndex>=0;returning=false;alternativeReturn=false;exitRoute.Clear();returnIndex=-1;nextCoverCheck=0f;coverVotes=0;pendingEntrance=-1;
            }
            if(underCover)ExploreNearby(player.transform.position,player.transform);
            if(returning&&alternativeReturn)
            {
                if(exitRouteIndex<exitRoute.Count&&(exitRoute[exitRouteIndex]-player.transform.position).sqrMagnitude>225f){returning=false;alternativeReturn=false;exitRoute.Clear();}
            }
            if(returning&&alternativeReturn)
            {
                while(exitRouteIndex<exitRoute.Count&&(exitRoute[exitRouteIndex]-player.transform.position).sqrMagnitude<.64f)exitRouteIndex++;
                if(exitRouteIndex<exitRoute.Count)return;
                returning=false;alternativeReturn=false;
            }
            if(returning)
            {
                while(returnIndex>=returnStopIndex&&returnIndex<trail.Count&&(trail[returnIndex]-player.transform.position).sqrMagnitude<4f)returnIndex--;
                if(returnIndex<returnStopIndex||returnIndex>=trail.Count){returning=false;returnIndex=-1;}
                else return;
            }
            Vector3 position=player.transform.position;
            if(trail.Count>0&&(trail[trail.Count-1]-position).sqrMagnitude>225f){trail.Clear();entranceIndex=-1;pendingEntrance=-1;underCover=false;coverVotes=0;nextCoverCheck=0f;}
            bool moved=trail.Count==0||(trail[trail.Count-1]-position).sqrMagnitude>=2.25f;
            if(moved&&trail.Count>=4096){trail.RemoveRange(0,256);entranceIndex=entranceIndex>=256?entranceIndex-256:-1;pendingEntrance=pendingEntrance>=256?pendingEntrance-256:-1;}
            if(moved)trail.Add(position);
            if(Time.unscaledTime>=nextCoverCheck)
            {
                nextCoverCheck=Time.unscaledTime+.4f;
                Vector3 origin=position+Vector3.up*.5f;
                int hits=0;
                if(HasOverhead(origin,player.transform))hits++;
                if(HasOverhead(origin+Vector3.right,player.transform))hits++;
                if(HasOverhead(origin-Vector3.right,player.transform))hits++;
                if(HasOverhead(origin+Vector3.forward,player.transform))hits++;
                if(HasOverhead(origin-Vector3.forward,player.transform))hits++;
                bool covered=hits>=4;
                if(covered==underCover){coverVotes=0;pendingEntrance=-1;}
                else
                {
                    if(coverVotes==0)pendingEntrance=Mathf.Max(0,trail.Count-2);
                    coverVotes++;
                    if(coverVotes>=3)
                    {
                        if(!covered)RememberExit(position);
                        else if(pendingEntrance>=0&&pendingEntrance<trail.Count)RememberExit(trail[pendingEntrance]);
                        underCover=covered;
                        entranceIndex=covered?pendingEntrance:-1;
                        coverVotes=0;pendingEntrance=-1;
                    }
                }
            }

            state.mapTrail=trail;
            state.mapEntrance=entranceIndex;
            state.mapKnownExits=observedExits;
        }
        private readonly System.Collections.Generic.HashSet<Vector3> explored=new System.Collections.Generic.HashSet<Vector3>();
        private static Vector3 CellKey(Vector3 p)=>new Vector3(Mathf.Round(p.x/1.5f)*1.5f,Mathf.Round(p.y),Mathf.Round(p.z/1.5f)*1.5f);
        private void RememberCell(Vector3 p)
        {
            if(trailSave==null)return;
            var key=CellKey(p);
            if(explored.Contains(key))return;
            if(explored.Count>=16384)
            {
                int count=Mathf.Min(256,trailSave.exploredMapCells.Count);
                for(int i=0;i<count;i++)explored.Remove(trailSave.exploredMapCells[i]);
                trailSave.exploredMapCells.RemoveRange(0,count);
            }
            if(!explored.Add(key))return;
            trailSave.exploredMapCells.Add(key);exploreRevision++;
        }
        private Texture2D interiorTexture;
        private int cachedFloor=int.MinValue;
        private Vector3 cachedCenter;
        private readonly System.Collections.Generic.List<float> detectedFloors=new System.Collections.Generic.List<float>();
        private Vector3 floorScanCenter;
        private bool floorScanValid;
        private int floorOffset;
        private void DetectFloors(Vector3 center)
        {
            if(floorScanValid&&(floorScanCenter-center).sqrMagnitude<1f)return;
            floorScanValid=true;floorScanCenter=center;detectedFloors.Clear();
            for(int z=-2;z<=2;z++)
            for(int x=-2;x<=2;x++)
            {
                var origin=center+new Vector3(x*4f,15f,z*4f);
                foreach(var hit in Physics.RaycastAll(origin,Vector3.down,30f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    if(hit.normal.y<.8f||hit.collider.transform.IsChildOf(PlayerController.Instance.transform)||hit.collider.attachedRigidbody!=null)continue;
                    if(Physics.CheckCapsule(hit.point+Vector3.up*.4f,hit.point+Vector3.up*1.6f,.28f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    float h=hit.point.y;
                    if(!detectedFloors.Exists(v=>Mathf.Abs(v-h)<1.4f))detectedFloors.Add(h);
                }
            }
            detectedFloors.Sort();
        }
        private bool interiorMode;
        private Texture2D overhead,partialOverhead;
        private int capturedScene=-1,captureScene=-1,failedScene=-1,captureTile,lastCaptureFrame=-1;
        private float zoom=1f;
        private void CaptureOverhead()
        {
            int scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if((overhead&&capturedScene==scene)||failedScene==scene||lastCaptureFrame==Time.frameCount)return;
            if(captureScene!=scene)
            {
                ReleaseOverhead();
                captureScene=scene;
            }
            lastCaptureFrame=Time.frameCount;
            const int columns=LandscapeStreamingRules.AtlasColumns,rows=LandscapeStreamingRules.AtlasRows;
            const int pixels=LandscapeStreamingRules.AtlasTilePixels;
            int column=captureTile%columns,row=captureTile/columns;
            float width=(WorldAtlas.MaxX-WorldAtlas.MinX)/columns;
            float depth=(WorldAtlas.MaxZ-WorldAtlas.MinZ)/rows;
            var center=new Vector3(
                LandscapeStreamingRules.TileCenter(WorldAtlas.MinX,WorldAtlas.MaxX,columns,column),1800f,
                LandscapeStreamingRules.TileCenter(WorldAtlas.MinZ,WorldAtlas.MaxZ,rows,row));
            if(!partialOverhead)
                partialOverhead=new Texture2D(columns*pixels,rows*pixels,TextureFormat.RGBA32,false)
                    {name="Atlas actual world overhead",wrapMode=TextureWrapMode.Clamp};
            var cameraObject=new GameObject("Atlas overhead tile capture");
            cameraObject.hideFlags=HideFlags.HideAndDontSave;
            var camera=cameraObject.AddComponent<Camera>();
            camera.enabled=false;
            camera.orthographic=true;
            camera.orthographicSize=depth*.5f;
            camera.aspect=width/depth;
            camera.transform.position=center;
            camera.transform.rotation=Quaternion.Euler(90f,0f,0f);
            camera.nearClipPlane=.3f;camera.farClipPlane=2500f;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.07f,.13f,.17f);
            camera.allowHDR=false;camera.allowMSAA=false;
            camera.depthTextureMode=DepthTextureMode.None;
            var tile=RenderTexture.GetTemporary(pixels,pixels,24,RenderTextureFormat.ARGB32);
            camera.targetTexture=tile;
            RenderTexture previous=RenderTexture.active;
            bool fog=RenderSettings.fog;
            try
            {
                // Capture one real piece per frame, keeping the authored geography as fallback
                // until every tile is available. The map stays independent of player residency.
                RenderSettings.fog=false;
                using var landscape=WildLandscapeStreamer.Instance?.PrepareAtlasTile(center,width*.5f,depth*.5f);
                var range=WorldRenderRange.Instance;
                if(range)range.RenderAtlas(camera);else camera.Render();
                RenderTexture.active=tile;
                partialOverhead.ReadPixels(new Rect(0,0,pixels,pixels),column*pixels,row*pixels,false);
                captureTile++;
                if(captureTile==columns*rows)
                {
                    partialOverhead.Apply(false,true);
                    overhead=partialOverhead;
                    partialOverhead=null;
                    capturedScene=scene;
                }
            }
            catch(System.Exception ex)
            {
                Debug.LogWarning("Atlas overhead unavailable ("+ex.GetType().Name+").");
                ReleaseOverhead();
                failedScene=scene;
            }
            finally
            {
                RenderSettings.fog=fog;
                RenderTexture.active=previous;
                camera.targetTexture=null;
                RenderTexture.ReleaseTemporary(tile);
                UnityEngine.Object.Destroy(cameraObject);
            }
        }
        internal void PrepareOpen()
        {
            interiorMode=underCover;floorOffset=0;
            controllerNavigation.Reset(GameInput.ActiveGamepad);
        }
        internal void ReleaseOverhead()
        {
            if(overhead)UnityEngine.Object.Destroy(overhead);
            if(partialOverhead)UnityEngine.Object.Destroy(partialOverhead);
            overhead=null;partialOverhead=null;
            capturedScene=-1;captureScene=-1;failedScene=-1;captureTile=0;lastCaptureFrame=-1;
            if(interiorTexture)UnityEngine.Object.Destroy(interiorTexture);
            interiorTexture=null;cachedFloor=int.MinValue;floorScanValid=false;
        }
        private Vector2 pan;
        private WorldAtlas.Place selected;
        private Vector2 detailScroll,placeScroll;
        private static readonly string[] Regions={"Alle","Hafen","Brüche","Industrie","Oberstadt","Monolith"};
        internal static bool CanPanWorldMap(bool panModifierHeld,bool stickNavigating)=>panModifierHeld||!stickNavigating;
        internal void ReadController(Gamepad pad)
        {
            var atlas=WorldAtlas.Current;
            var director=CampaignDirector.Instance;
            if(atlas==null||!director)return;
            bool panModifierHeld=pad.buttonNorth.isPressed;
            GamepadMenuInput menuInput;
            if(panModifierHeld)
            {
                controllerNavigation.Reset(null);
                menuInput=default;
            }
            else menuInput=controllerNavigation.Read(pad);
            int next=chapter;
            if(!interiorMode&&menuInput.Left)next=(chapter+5)%6;
            if(!interiorMode&&menuInput.Right)next=(chapter+1)%6;
            if(next!=chapter){chapter=next;selected=null;detailScroll=placeScroll=Vector2.zero;zoom=1f;pan=Vector2.zero;}
            if(pad.buttonWest.wasPressedThisFrame){interiorMode=!interiorMode;floorOffset=0;ReleaseOverhead();}
            if(interiorMode)
            {
                if(menuInput.Right)StartShortReturn();
                if(pad.buttonSouth.wasPressedThisFrame)ToggleReturn();
                if(pad.buttonNorth.wasPressedThisFrame||menuInput.Up)floorOffset=Mathf.Min(12,floorOffset+1);
                if(menuInput.Down)floorOffset=Mathf.Max(-12,floorOffset-1);
                if(pad.leftStickButton.wasPressedThisFrame)floorOffset=0;
                return;
            }
            if(pad.leftStickButton.wasPressedThisFrame){zoom=1f;pan=Vector2.zero;}
            if(pad.rightStickButton.wasPressedThisFrame)zoom=zoom>=3f?1f:Mathf.Min(3f,zoom+.5f);
            if(CanPanWorldMap(panModifierHeld,controllerNavigation.StickNavigating))
                pan+=pad.leftStick.ReadValue()*Time.unscaledDeltaTime*450f;
            var visible=atlas.Places.Where(p=>chapter==0||p.Site.Chapter==chapter).ToArray();
            if(visible.Length==0)return;
            int index=System.Array.IndexOf(visible,selected);
            if(menuInput.Down||menuInput.Up)
            {
                index=index<0?0:(index+(menuInput.Down?1:visible.Length-1))%visible.Length;
                selected=visible[index];detailScroll=Vector2.zero;placeScroll.y=Mathf.Max(0,index*27-27);
            }
            detailScroll.y=Mathf.Max(0,detailScroll.y-pad.rightStick.ReadValue().y*180f*Time.unscaledDeltaTime);
            if(selected!=null&&pad.buttonSouth.wasPressedThisFrame)
            {
                var mission=director.Catalog.Missions.FirstOrDefault(m=>director.IsAvailable(m)&&m.Objectives[director.CompletedSteps(m)].Site==selected.Site);
                if(mission!=null)director.Select(mission);
            }
        }
        internal void Draw(float x,float y)
        {
            var atlas=WorldAtlas.Current;
            var director=CampaignDirector.Instance;
            if(atlas==null || !director) return;
            if(GUI.Button(new Rect(x+460,y,205,27),interiorMode?"Weltkarte":"Innenansicht · Quadrat")){interiorMode=!interiorMode;floorOffset=0;ReleaseOverhead();}
            if(interiorMode){DrawInterior(x,y+34);return;}
            for(int i=0;i<6;i++)
                if(InterfaceSurface.Tab(new Rect(x+i*76,y,73,27),Regions[i],chapter==i)&&chapter!=i)
                { chapter=i;selected=null;detailScroll=Vector2.zero;placeScroll=Vector2.zero;zoom=1f;pan=Vector2.zero; }
            var visible=atlas.Places.Where(p=>chapter==0||p.Site.Chapter==chapter).ToArray();
            var towns=atlas.Settlements.Where(t=>chapter==0||t.Chapter==chapter).ToArray();
            if(visible.Length==0){GUI.Label(new Rect(x,y+40,440,40),"Keine Orte in diesem Sektor",InterfaceSurface.Text());return;}
            Rect map=new Rect(x,y+34,440,230);
            float minX=chapter==0?WorldAtlas.MinX:Mathf.Max(WorldAtlas.MinX,visible.Min(p=>p.Site.Position.x)-90);
            float maxX=chapter==0?WorldAtlas.MaxX:Mathf.Min(WorldAtlas.MaxX,visible.Max(p=>p.Site.Position.x)+90);
            float minZ=chapter==0?WorldAtlas.MinZ:Mathf.Max(WorldAtlas.MinZ,visible.Min(p=>p.Site.Position.z)-90);
            float maxZ=chapter==0?WorldAtlas.MaxZ:Mathf.Min(WorldAtlas.MaxZ,Mathf.Max(visible.Max(p=>p.Site.Position.z),towns.Length>0?towns.Max(t=>t.Center.z):visible.Max(p=>p.Site.Position.z))+90);
            if(Event.current.type==EventType.ScrollWheel&&map.Contains(Event.current.mousePosition))
            {zoom=Mathf.Clamp(zoom-Event.current.delta.y*.12f,1f,3f);Event.current.Use();}
            if(Event.current.type==EventType.MouseDrag&&Event.current.button==0&&map.Contains(Event.current.mousePosition))
            {pan+=new Vector2(-Event.current.delta.x,Event.current.delta.y)*Mathf.Max(maxX-minX,maxZ-minZ)/map.width/zoom;Event.current.Use();}
            float baseWidth=maxX-minX,baseHeight=maxZ-minZ;
            float halfX=baseWidth/(2f*zoom),halfZ=baseHeight/(2f*zoom);
            pan.x=Mathf.Clamp(pan.x,-baseWidth*.5f+halfX,baseWidth*.5f-halfX);
            pan.y=Mathf.Clamp(pan.y,-baseHeight*.5f+halfZ,baseHeight*.5f-halfZ);
            float cx=(minX+maxX)*.5f+pan.x,cz=(minZ+maxZ)*.5f+pan.y;
            minX=cx-halfX;maxX=cx+halfX;minZ=cz-halfZ;maxZ=cz+halfZ;
            float scale=Mathf.Min((map.width-16)/(maxX-minX),(map.height-16)/(maxZ-minZ));
            Vector2 Point(Vector3 v)=>new Vector2(map.center.x+(v.x-(minX+maxX)/2)*scale,map.center.y-(v.z-(minZ+maxZ)/2)*scale);
            bool Inside(Vector3 v)=>v.x>=minX&&v.x<=maxX&&v.z>=minZ&&v.z<=maxZ;
            var old=GUI.color;
            Fill(map,new Color(.08f,.12f,.15f,.98f));
            var topLeft=Point(new Vector3(minX,0,maxZ));
            var bottomRight=Point(new Vector3(maxX,0,minZ));
            var imageRect=Rect.MinMaxRect(topLeft.x,topLeft.y,bottomRight.x,bottomRight.y);
            var uv=Rect.MinMaxRect((minX-WorldAtlas.MinX)/(WorldAtlas.MaxX-WorldAtlas.MinX),
                (minZ-WorldAtlas.MinZ)/(WorldAtlas.MaxZ-WorldAtlas.MinZ),
                (maxX-WorldAtlas.MinX)/(WorldAtlas.MaxX-WorldAtlas.MinX),
                (maxZ-WorldAtlas.MinZ)/(WorldAtlas.MaxZ-WorldAtlas.MinZ));
            if(Event.current.type==EventType.Repaint&&!overhead)CaptureOverhead();
            if(overhead)GUI.DrawTextureWithTexCoords(imageRect,overhead,uv);
            else if(atlas.MapTexture)GUI.DrawTextureWithTexCoords(imageRect,atlas.MapTexture,uv);
            // World-coordinate grid stays aligned when switching regional views.
            for(float gx=Mathf.Ceil(minX/200f)*200f;gx<maxX;gx+=200f)
                Line(Point(new Vector3(gx,0,minZ)),Point(new Vector3(gx,0,maxZ)),new Color(.75f,.88f,.9f,.16f),.7f);
            for(float gz=Mathf.Ceil(minZ/200f)*200f;gz<maxZ;gz+=200f)
                Line(Point(new Vector3(minX,0,gz)),Point(new Vector3(maxX,0,gz)),new Color(.75f,.88f,.9f,.16f),.7f);
            Fill(new Rect(imageRect.x,imageRect.y,imageRect.width,1),InterfaceSurface.Accent);
            Fill(new Rect(imageRect.x,imageRect.yMax-1,imageRect.width,1),InterfaceSurface.Accent);
            Fill(new Rect(imageRect.x,imageRect.y,1,imageRect.height),InterfaceSurface.Accent);
            Fill(new Rect(imageRect.xMax-1,imageRect.y,1,imageRect.height),InterfaceSurface.Accent);

            Fill(new Rect(map.x+5,map.y+4,30,40),new Color(.025f,.055f,.075f,.9f));
            GUI.Label(new Rect(map.x+5,map.y+4,30,19),"N",InterfaceSurface.Text(13,TextAnchor.MiddleCenter));
            Line(new Vector2(map.x+20,map.y+38),new Vector2(map.x+20,map.y+23),InterfaceSurface.Accent,2);
            Line(new Vector2(map.x+15,map.y+28),new Vector2(map.x+20,map.y+23),InterfaceSurface.Accent,2);
            Line(new Vector2(map.x+25,map.y+28),new Vector2(map.x+20,map.y+23),InterfaceSurface.Accent,2);
            foreach(var route in atlas.Routes)
            {
                if(!visible.Contains(route.A)||!visible.Contains(route.B))continue;
                Vector2 start=Point(route.A.Site.Position),end=Point(route.B.Site.Position);
                if(!ClipSegment(imageRect,ref start,ref end))continue;
                bool inter=route.A.Site.Chapter!=route.B.Site.Chapter;
                Line(start,end,inter?new Color(.82f,.72f,.43f):new Color(.65f,.7f,.7f),inter?1.8f:1.1f);
            }
            foreach(var town in towns)
            {
                var anchor=visible.FirstOrDefault(p=>p.Site.Chapter==town.Chapter&&Vector3.Distance(p.Site.Position,town.Center)<60f&&
                    (p.Site.Name.Contains("Siedlung")||p.Site.Name=="Schichthaus"||p.Site.Name=="Wintergarten"||p.Site.Name=="Atemgarten"));
                if(anchor==null||!Inside(town.Center)||!Inside(anchor.Site.Position))continue;
                Vector2 pos=Point(town.Center);
                Line(Point(anchor.Site.Position),pos,new Color(.45f,.85f,.55f),1.2f);
                Fill(new Rect(pos.x-3,pos.y-3,6,6),new Color(.45f,.85f,.55f));
            }
            var objective=director.Objective;
            for(int i=0;i<visible.Length;i++)
            {
                var place=visible[i];
                if(!Inside(place.Site.Position))continue;
                Vector2 pos=Point(place.Site.Position);
                bool target=objective?.Site==place.Site;
                GUI.color=target?Color.yellow:place==selected?Color.white:place.IsOutpost?Color.Lerp(WorldAtlas.Palette[place.Site.Chapter-1],Color.white,.4f):WorldAtlas.Palette[place.Site.Chapter-1];
                float size=chapter==0?(place.IsOutpost?9:13):19;
                if(target||place==selected)
                {
                    Color ring=target?new Color(1f,.8f,.2f):InterfaceSurface.Accent;
                    float outer=size+6;
                    Fill(new Rect(pos.x-outer/2,pos.y-outer/2,outer,1.5f),ring);
                    Fill(new Rect(pos.x-outer/2,pos.y+outer/2,outer,1.5f),ring);
                    Fill(new Rect(pos.x-outer/2,pos.y-outer/2,1.5f,outer),ring);
                    Fill(new Rect(pos.x+outer/2,pos.y-outer/2,1.5f,outer),ring);
                }
                string label=chapter==0?"":(i+1).ToString();
                if(GUI.Button(new Rect(pos.x-size/2,pos.y-size/2,size,size),label))
                {selected=place;detailScroll=Vector2.zero;}
                GUI.color=old;
            }
            var archives=FieldArchiveWorld.Instance;
            if(archives)
                foreach(var entry in archives.Entries)
                    if(archives.Found(entry)&&(chapter==0||chapter==entry.Chapter)&&Inside(entry.Position))
                    {
                        Vector2 p=Point(entry.Position);
                        Fill(new Rect(p.x-2,p.y-2,4,4),new Color(.25f,.9f,1f));
                    }
            if(director.SceneObjective&&Inside(director.SceneObjective.Marker))
            {
                Vector2 p=Point(director.SceneObjective.Marker);
                Fill(new Rect(p.x-2,p.y-2,4,4),Color.yellow);
            }
            if(PlayerController.Instance&&Inside(PlayerController.Instance.transform.position))
            {
                Vector2 p=Point(PlayerController.Instance.transform.position);
                Vector3 forward=PlayerController.Instance.transform.forward;
                Vector2 heading=new Vector2(forward.x,-forward.z).normalized;
                Fill(new Rect(p.x-4,p.y-4,8,8),new Color(.05f,.1f,.14f));
                Fill(new Rect(p.x-2,p.y-2,4,4),Color.white);
                Line(p,p+heading*13f,Color.white,2f);
            }
            GUI.color=old;
            GUI.Label(new Rect(map.xMax-100,map.y+4,95,22),$"Zoom {zoom:F1}×",InterfaceSurface.Text(13,TextAnchor.MiddleRight));
            float hundred=100f*scale;
            Line(new Vector2(map.x+10,map.yMax-10),new Vector2(map.x+10+hundred,map.yMax-10),Color.white,2);
            GUI.Label(new Rect(map.x+10,map.yMax-32,80,22),"100 m");
            string[] legend={"Spieler","Ziel","Siedlung","Fund"};
            Color[] colors={Color.white,new Color(1f,.8f,.2f),new Color(.45f,.85f,.55f),InterfaceSurface.Accent};
            for(int i=0;i<legend.Length;i++)
            {
                float lx=x+i*110;
                Fill(new Rect(lx+4,y+274,8,8),colors[i]);
                GUI.Label(new Rect(lx+17,y+267,90,23),legend[i],InterfaceSurface.Text(13));
            }
            if(GameInput.ActiveGamepad!=null)
                GUI.Label(new Rect(x,y+293,440,20),"Linker Stick: Orte · △ halten + Stick: Karte verschieben · X: Mission wählen",
                    InterfaceSurface.Text(12));
            Rect panel=new Rect(x+452,y+34,215,230);
            InterfaceSurface.Panel(panel,EnvironmentStoryWorld.Instance?$"Orte · Spuren {EnvironmentStoryWorld.Instance.DiscoveredCount}/70":"Ortsverzeichnis");
            placeScroll=GUI.BeginScrollView(new Rect(panel.x+7,panel.y+25,201,88),placeScroll,
                new Rect(0,0,180,Mathf.Max(87,visible.Length*27)));
            for(int i=0;i<visible.Length;i++)
            {
                var place=visible[i];
                string prefix=(chapter==0?Regions[place.Site.Chapter]+" · ":(i+1)+". ")+(place.IsOutpost?"Außen · ":"");
                if(GUI.Toggle(new Rect(0,i*27,179,25),selected==place,prefix+place.Site.Name,GUI.skin.button)&&selected!=place)
                {selected=place;detailScroll=Vector2.zero;}
            }
            GUI.EndScrollView();
            if(selected==null){GUI.Label(new Rect(panel.x+9,panel.y+116,197,75),"Wähle einen Ort auf der Karte oder in der Liste.",InterfaceSurface.Text());return;}
            var style=InterfaceSurface.Text();
            string body=selected.Site.Name+"\n\n"+selected.Description;
            var history=EnvironmentStoryWorld.Instance;
            if(history)
            {
                var record=history.ForSite(selected.Site);
                if(record!=null)
                    body+=history.Discovered(record)?"\n\n"+record.Title+"\n"+history.CurrentText(record):"\n\nOrtsgeschichte: vor Ort noch nicht untersucht.";
            }
            var open=director.Catalog.Missions.Where(m=>director.IsAvailable(m)&&m.Objectives[director.CompletedSteps(m)].Site==selected.Site).ToArray();
            if(open.Length>0)body+="\n\nVerfügbare Ziele:";
            float height=style.CalcHeight(new GUIContent(body),178);
            detailScroll=GUI.BeginScrollView(new Rect(panel.x+8,panel.y+116,199,105),detailScroll,new Rect(0,0,178,Mathf.Max(104,height+open.Length*30)));
            GUI.Label(new Rect(0,0,178,height),body,style);
            for(int i=0;i<open.Length;i++)
                if(GUI.Button(new Rect(0,height+i*30,178,28),open[i].Title))director.Select(open[i]);
            GUI.EndScrollView();
        }
        internal bool TryReturnTarget(out Vector3 target)
        {
            target=Vector3.zero;
            if(returning&&alternativeReturn&&exitRouteIndex<exitRoute.Count){target=exitRoute[exitRouteIndex];return true;}
            if(!returning||returnIndex<0||returnIndex>=trail.Count)return false;
            target=trail[returnIndex];return true;
        }

        private void ToggleReturn()
        {
            if(returning){returning=false;alternativeReturn=false;returnIndex=-1;return;}
            if(trail.Count<2||entranceIndex<0)return;
            alternativeReturn=false;
            returnIndex=trail.Count-1;
            returnStopIndex=entranceIndex;
            returning=true;
        }

        private void StartShortReturn()
        {
            var player=PlayerController.Instance;
            if(player&&BuildAlternativeRoute(player.transform.position)){alternativeReturn=true;returning=true;}
        }

        private void DrawInterior(float x,float y)
        {
            var player=PlayerController.Instance;
            if(!player)return;
            Rect map=new Rect(x,y,440,230);
            InterfaceSurface.Panel(map,"LOKALE EBENE");
            float baseY=player.transform.position.y;
            float groundY=baseY;
            if(TryGround(player.transform.position+Vector3.up*.2f,4f,player.transform,out RaycastHit ground))groundY=ground.point.y;
            DetectFloors(player.transform.position);
            int current=0;
            float best=float.PositiveInfinity;
            for(int i=0;i<detectedFloors.Count;i++)
            {
                float distance=Mathf.Abs(detectedFloors[i]-groundY);
                if(distance<best){best=distance;current=i;}
            }
            int chosen=Mathf.Clamp(current+floorOffset,0,Mathf.Max(0,detectedFloors.Count-1));
            if(detectedFloors.Count>0)floorOffset=chosen-current;
            float elevation=detectedFloors.Count>0?detectedFloors[chosen]:groundY+floorOffset*3f;
            const int cells=40;
            const float spacing=1.5f;
            float cell=4.8f;
            Vector3 center=player.transform.position;
            center.x=Mathf.Round(center.x/spacing)*spacing;center.z=Mathf.Round(center.z/spacing)*spacing;
            if(Event.current.type==EventType.Repaint)
            {
                if(!interiorTexture||cachedFloor!=floorOffset||cachedRevision!=exploreRevision||(cachedCenter-center).sqrMagnitude>1f)
                {
                    if(!interiorTexture)interiorTexture=new Texture2D(cells,cells,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                    var pixels=new Color32[cells*cells];
                    for(int iz=0;iz<cells;iz++)
                    for(int ix=0;ix<cells;ix++)
                    {
                        Vector3 origin=new Vector3(center.x+(ix-cells/2)*spacing,elevation+1.4f,center.z+(iz-cells/2)*spacing);
                        if(!TryGround(origin,2.6f,player.transform,out RaycastHit hit))continue;
                        if(hit.normal.y<.65f||hit.collider.transform.IsChildOf(player.transform))continue;
                        bool blocked=Physics.CheckCapsule(hit.point+Vector3.up*.35f,hit.point+Vector3.up*1.55f,.3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                        bool known=explored.Contains(CellKey(hit.point));
                        if(floorOffset==0&&(hit.point-center).sqrMagnitude<100f&&!blocked)
                        {
                            Vector3 sight=hit.point+Vector3.up*.8f;
                            if(!Physics.Linecast(center+Vector3.up*.3f,sight,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                            {RememberCell(hit.point);known=true;}
                        }
                        if(!known)continue;
                        pixels[iz*cells+ix]=blocked?new Color32(64,79,87,255):new Color32(87,145,140,255);
                    }
                    interiorTexture.SetPixels32(pixels);interiorTexture.Apply(false,false);
                    cachedFloor=floorOffset;cachedCenter=center;cachedRevision=exploreRevision;
                }
                GUI.DrawTexture(new Rect(map.center.x-cells*.5f*cell,map.center.y-(cells*.5f-1)*cell,cells*cell,cells*cell),interiorTexture);
                Vector2 LocalPoint(Vector3 p)=>map.center+new Vector2(p.x-center.x,center.z-p.z)*(cell/spacing);
                for(int i=1;i<trail.Count;i++)
                {
                    Vector3 a=trail[i-1],b=trail[i];
                    if(Mathf.Abs(a.y-baseY+(detectedFloors.Count>0?detectedFloors[current]:groundY)-elevation)>1.5f||Mathf.Abs(b.y-baseY+(detectedFloors.Count>0?detectedFloors[current]:groundY)-elevation)>1.5f||(a-b).sqrMagnitude>36f)continue;
                    Vector2 pa=LocalPoint(a),pb=LocalPoint(b);
                    if(map.Contains(pa)&&map.Contains(pb))Line(pa,pb,InterfaceSurface.Accent,2f);
                }
                // Mark observed elevation transitions, not hypothetical stairs.
                for(int i=1;i<trail.Count;i++)
                {
                    Vector3 a=trail[i-1],b=trail[i];
                    float dy=b.y-a.y;
                    if(Mathf.Abs(dy)<.65f||(a-b).sqrMagnitude>36f)continue;
                    float reference=detectedFloors.Count>0?detectedFloors[current]:groundY;
                    if(Mathf.Abs(a.y-baseY+reference-elevation)>1.5f)continue;
                    Vector2 p=LocalPoint(a);
                    if(!map.Contains(p))continue;
                    Fill(new Rect(p.x-5,p.y-5,10,10),new Color(.82f,.64f,.25f));
                    GUI.Label(new Rect(p.x-7,p.y-10,15,20),dy>0?"↑":"↓",InterfaceSurface.Text(12,TextAnchor.MiddleCenter));
                }
                foreach(var exit in observedExits)
                {
                    if(Mathf.Abs(exit.y-baseY+(detectedFloors.Count>0?detectedFloors[current]:groundY)-elevation)>1.5f)continue;
                    Vector2 ep=LocalPoint(exit);if(map.Contains(ep))Fill(new Rect(ep.x-4,ep.y-4,8,8),new Color(.4f,.9f,.55f));
                }
                if(chosen==current){var p=LocalPoint(player.transform.position);Fill(new Rect(p.x-3,p.y-3,6,6),Color.white);}
                // Oldest retained waypoint is a return reference, not a certified exit.
                if(trail.Count>0)
                {
                    Vector3 start=trail[entranceIndex>=0?entranceIndex:0];
                    Vector2 p=LocalPoint(start);
                    float reference=detectedFloors.Count>0?detectedFloors[current]:groundY;
                    if(map.Contains(p)&&Mathf.Abs(start.y-baseY+reference-elevation)<1.5f)
                    {
                        Fill(new Rect(p.x-5,p.y-5,10,10),new Color(.4f,.9f,.55f));
                        GUI.Label(new Rect(p.x+7,p.y-10,100,20),entranceIndex>=0?"Möglicher Eingang":"Wegbeginn",InterfaceSurface.Text(12));
                    }
                }
            }
            InterfaceSurface.Panel(new Rect(x+452,y,215,230),"EBENEN");
            GUI.Label(new Rect(x+464,y+30,190,40),$"Erkannte Höhen: {detectedFloors.Count} · {elevation:F1} m",InterfaceSurface.Text());
            if(GUI.Button(new Rect(x+464,y+78,190,32),"Ebene höher"))floorOffset=Mathf.Min(12,floorOffset+1);
            if(GUI.Button(new Rect(x+464,y+118,190,32),"Ebene tiefer"))floorOffset=Mathf.Max(-12,floorOffset-1);
            if(GUI.Button(new Rect(x+464,y+158,190,32),"Aktuelle Ebene"))floorOffset=0;
            bool previousEnabled=GUI.enabled;
            GUI.enabled=previousEnabled&&(returning||entranceIndex>=0&&trail.Count>=2);
            if(GUI.Button(new Rect(x+464,y+194,190,28),returning?"Rückweg beenden":"Rückweg starten · X"))ToggleReturn();
            GUI.enabled=previousEnabled;
            string hint="Cyan: Laufweg · Gold: Höhenwechsel · Grün: Wegbeginn";
            if(TryReturnTarget(out Vector3 target))
            {
                Vector3 delta=target-player.transform.position;
                hint=$"Rückweg: {delta.magnitude:F1} m zum Wegpunkt · "+(delta.y>1.5f?"höher":delta.y< -1.5f?"tiefer":"gleiche Höhe");
                Vector2 p=map.center+new Vector2(delta.x,-delta.z)*(cell/spacing);
                if(map.Contains(p)&&Mathf.Abs(target.y-baseY+(detectedFloors.Count>0?detectedFloors[current]:groundY)-elevation)<1.5f)Fill(new Rect(p.x-5,p.y-5,10,10),Color.yellow);
            }
            GUI.Label(new Rect(x,y+233,440,30),hint,InterfaceSurface.Text(13));
            bool enabled=GUI.enabled;GUI.enabled=enabled&&(entranceIndex>=0||observedExits.Count>0);
            if(GUI.Button(new Rect(x+452,y+233,215,28),"Kurzer Rückweg · Rechts"))StartShortReturn();
            GUI.enabled=enabled;
        }

        private static void Fill(Rect r,Color color)
        { var previous=GUI.color;GUI.color=color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=previous; }
        private static void Line(Vector2 a,Vector2 b,Color color,float width)
        {
            Vector2 d=b-a;var old=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,a);
            Fill(new Rect(a.x,a.y-width/2,d.magnitude,width),color);GUI.matrix=old;
        }
        private static bool ClipSegment(Rect bounds,ref Vector2 a,ref Vector2 b)
        {
            Vector2 origin=a,delta=b-a;
            float lo=0f,hi=1f;
            bool Edge(float p,float q)
            {
                if(Mathf.Abs(p)<.00001f)return q>=0f;
                float t=q/p;
                if(p<0f)lo=Mathf.Max(lo,t);else hi=Mathf.Min(hi,t);
                return lo<=hi;
            }
            if(!Edge(-delta.x,origin.x-bounds.xMin)||!Edge(delta.x,bounds.xMax-origin.x)||
               !Edge(-delta.y,origin.y-bounds.yMin)||!Edge(delta.y,bounds.yMax-origin.y))return false;
            a=origin+delta*lo;b=origin+delta*hi;return true;
        }
    }
}