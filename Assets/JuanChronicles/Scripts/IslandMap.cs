using UnityEngine;

namespace AntingAnting
{
    public sealed class IslandMap
    {
        readonly ChronicleGame game; readonly Camera cam; readonly Transform juan;readonly ReelPlayer drawing;
        readonly Bounds mapBounds;
        readonly int openRegions;
        readonly SpriteRenderer[] keys = new SpriteRenderer[4];
        readonly Vector2[] keyFeet = new Vector2[4];
        readonly IslandDepth depth;
        readonly Transform banca;
        enum FerryPhase { Docked, Approaching, Boarding, Sailing, Disembarking }
        FerryPhase ferryPhase;
        int nextWaterPoint;
        float keyTime;
        readonly float[] searchTime=new float[4];
        readonly bool[] discovered=new bool[4];
        int nearbyKey=-1;
        bool onVolcano;
        readonly RectTransform[] badges = new RectTransform[4];
        RectTransform selectedNode;
        // Normalized source coordinates measured independently on all six 1774 by 887 plates.
        static readonly Vector2[] nodes={new Vector2(.104f,.864f),new Vector2(.371f,.657f),new Vector2(.510f,.205f),new Vector2(.827f,.286f)};
        static readonly string[] times={"Dusk","Evening","Night","Midnight","Dawn","Morning"};
        static readonly Vector2 tree=new Vector2(.082f,.262f), dock=new Vector2(.697f,.612f);
        // Follow the open water north of the mainland ridge and down the channel.
        static readonly Vector2[] crossingRoute = {
            MapPixel(613,60), MapPixel(662,51), MapPixel(741,65), MapPixel(796,105),
            MapPixel(807,148), MapPixel(806,201), MapPixel(798,246), MapPixel(787,290),
            MapPixel(789,343), MapPixel(800,389)
        };
        static readonly Vector2 mainlandLanding = MapPixel(613,106), volcanoLanding = MapPixel(836,365);
        string facing="S";float uiClock;int near=-1;bool ferry,interacting,equipping;
        static Vector2 Point(Vector2 uv)=>new Vector2((uv.x-.5f)*24,(.5f-uv.y)*12);
        static Vector2 MapPixel(float x,float y)=>Point(new Vector2(x/1200,y/600));
        public IslandMap(ChronicleGame g,ChronicleScene scene)
        {
            game=g;cam=scene.view;
            scene.mapPlate.sprite=Illustrations.Flat("Maps/"+g.Save.mapState);
            scene.mapPlate.sharedMaterial=Illustrations.Scenery;
            mapBounds=scene.mapPlate.bounds;
            openRegions=Mathf.Max(1,g.Save.unlockedStages.Count);
            if(g.Save.clears.Contains("forest"))
                Illustrations.Place(scene.transform,"Maps/cleared_trail_"+g.Save.mapState,Vector2.zero,
                    new Vector2(24,12),scene.mapPlate.sortingOrder+1).sharedMaterial=Illustrations.Scenery;
            depth=scene.gameObject.AddComponent<IslandDepth>();
            depth.Build(scene.mapPlate);
            for(int i=0;i<Campaign.Stages.Length;i++)
            {
                string region=Campaign.Stages[i];
                if(!g.Save.unlockedStages.Contains(region) || g.Save.keys.Contains(region))continue;
                keyFeet[i]=IslandRoads.KeyPosition(i,g.Save.Site(region));
                string art="Keys/"+region;
                Vector2 pixels=Illustrations.Flat(art).rect.size;
                keys[i]=Illustrations.Place(scene.transform,art,keyFeet[i]+Vector2.up*.2f,
                    pixels*(.46f/Mathf.Max(pixels.x,pixels.y)),4);
                keys[i].enabled=false;
            }
            int idx=Mathf.Max(0,Campaign.Index(g.Save.returnNode));
            juan=new GameObject("Juan on the island").transform;juan.SetParent(scene.transform,false);
            var spawn=g.Save.hasMapPosition
                ? new Vector2(g.Save.mapX,g.Save.mapY)
                : Point(nodes[idx])+new Vector2(-.26f,.045f);
            if (!float.IsFinite(spawn.x) || !float.IsFinite(spawn.y)) spawn = Point(nodes[idx]);
            IslandRoads.Constrain(spawn,openRegions,false,out float mainlandDistance);
            IslandRoads.Constrain(spawn,openRegions,true,out float islandDistance);
            onVolcano = islandDistance < mainlandDistance;
            var foot=Constrain(spawn);
            if(depth.BlocksFeet(foot))foot=IslandRoads.Constrain(spawn,openRegions,onVolcano,out _,0);
            juan.position=foot;
            drawing=new ReelPlayer(juan,6);drawing.Size=.43f;drawing.Play("juan/map_idle_S");
            if(g.Save.clears.Contains("river"))
                banca=depth.CreateBanca(onVolcano?crossingRoute[^1]:crossingRoute[0],g.Save.mapState);
            FrameCamera(0,true);
            depth.Sort(juan.position.y);
            DrawHud();
        }
        void StorePosition(Vector2 point)
        {
            juan.position=point;
            game.Save.mapX=point.x;
            game.Save.mapY=point.y;
            game.Save.hasMapPosition=true;
        }

        void Walk(Vector2 displacement)
        {
            // Keep the movement on the current connected road even during a long frame.
            int steps = Mathf.Max(1, Mathf.CeilToInt(displacement.magnitude / .06f));
            var step = displacement / steps;
            var point = (Vector2)juan.position;
            for(int i=0;i<steps;i++)
            {
                Vector2 next=Constrain(point+step);
                if(CanStep(point,next)){point=next;continue;}
                Vector2 slide=Constrain(point+new Vector2(step.x,0));
                if(CanStep(point,slide))point=slide;
                slide=Constrain(point+new Vector2(0,step.y));
                if(CanStep(point,slide))point=slide;
            }
            StorePosition(point);
        }

        bool CanStep(Vector2 from,Vector2 to)
        {
            // A projection onto another lane must not shortcut across a root, wall or shore.
            var middle=(from+to)*.5f;
            return (to-from).sqrMagnitude<.085f*.085f &&
                (Constrain(middle)-middle).sqrMagnitude<.000001f &&
                !depth.BlocksFeet(middle) && !depth.BlocksFeet(to);
        }

        void FrameCamera(float delta,bool snap=false)
        {
            float aspect=Mathf.Max(.01f,cam.aspect);
            float halfHeight=Mathf.Min(2.65f,Mathf.Min(mapBounds.extents.y,mapBounds.extents.x/aspect));
            float halfWidth=halfHeight*aspect;
            cam.orthographicSize=halfHeight;
            var pos=snap ? juan.position : Vector3.Lerp(cam.transform.position,juan.position,1-Mathf.Exp(-8*delta));
            cam.transform.position=new Vector3(Mathf.Clamp(pos.x,mapBounds.min.x+halfWidth,mapBounds.max.x-halfWidth),
                Mathf.Clamp(pos.y,mapBounds.min.y+halfHeight,mapBounds.max.y-halfHeight),-10);
        }

        public void FrameView(float dt)
        {
            FrameCamera(dt);
            PlaceMarkers();
        }

        void PlaceMarkers()
        {
            if(!selectedNode)return;
            if(selectedNode.gameObject.activeSelf)
            {
                var center=cam.WorldToScreenPoint(Point(nodes[near]));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(game.UI.Body,center,null,out var local);
                selectedNode.anchoredPosition=local;
            }
            for (int i = 0; i < badges.Length; i++)
            {
                var badge = badges[i];
                if (!badge) continue;
                var point = cam.WorldToScreenPoint(Point(nodes[i]));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(game.UI.Body, point, null, out var local);
                badge.anchoredPosition = local + Vector2.up * 22f;
            }
        }
        Vector2 Constrain(Vector2 point) => IslandRoads.Constrain(point,openRegions,onVolcano,out _);

        void UpdateKeys(float dt)
        {
            keyTime+=dt;nearbyKey=-1;
            for(int i=0;i<keys.Length;i++)
            {
                var art=keys[i];
                if(!art)continue;
                float lift=game.Prefs.reducedMotion?0:.04f*Mathf.Sin(keyTime*3+i);
                art.transform.position=keyFeet[i]+Vector2.up*(.2f+lift);
                var offset=keyFeet[i]-(Vector2)juan.position;
                float distance=offset.sqrMagnitude;
                bool close=(i==3)==onVolcano && distance<.82f*.82f && RevealsKey(keyFeet[i],offset);
                if(close && !discovered[i])
                {
                    nearbyKey=i;
                    if(game.Input.Move.sqrMagnitude<=.025f && !interacting)searchTime[i]+=dt;
                    else searchTime[i]=0;
                    if(searchTime[i]>=.6f)discovered[i]=true;
                }
                else searchTime[i]=0;
                art.enabled=close && discovered[i];
                if(!art.enabled || distance>.24f*.24f)continue;
                if(!game.Save.Collect(Campaign.Stages[i]))continue;
                art.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(art.gameObject);
                keys[i]=null;
                UpdateUI();
                game.Audio.Play("key");
                game.UI.Tell("Key found",keyFound:true);
                game.Persist();
                return;
            }
        }

        bool RevealsKey(Vector2 site,Vector2 offset)
        {
            for(int i=1;i<4;i++)
            {
                Vector2 sample=site-offset*(i*.25f);
                if((Constrain(sample)-sample).sqrMagnitude>.000001f || depth.BlocksFeet(sample))return false;
            }
            return true;
        }

        float walkPhase;
        void DrawTravel(Vector2 displacement,float dt)
        {
            bool walking=displacement.sqrMagnitude>.00000001f;
            // Preserve the step across a change of heading and ease into the faster map gait.
            float advance=Mathf.Min(displacement.magnitude/1.48f,dt/.42f);
            walkPhase=walking?Mathf.Repeat(walkPhase+advance,1):0;
            drawing.PosePhase=walking?walkPhase:-1;
            drawing.CyclePose=walking;
            drawing.Pose(Illustrations.Key("juan",walking?"map_walk":"map_idle",facing));
            drawing.Tick(dt);
            drawing.PosePhase=-1;
            drawing.CyclePose=false;
        }

        bool MovePassenger(Vector2 target,float dt)
        {
            Vector2 foot=juan.position;
            Vector2 offset=target-foot;
            bool walking=offset.sqrMagnitude>.000001f;
            if(walking)facing=Illustrations.Direction(offset);
            float step=3.6f*dt;
            juan.position=Vector2.MoveTowards(foot,target,step);
            DrawTravel((Vector2)juan.position-foot,dt);
            return offset.sqrMagnitude<=step*step;
        }

        void RideBanca(float dt)
        {
            // Leave the saved position on solid ground until Juan reaches the other dock.
            switch(ferryPhase)
            {
                case FerryPhase.Approaching:
                    if(MovePassenger(Constrain(onVolcano?volcanoLanding:mainlandLanding),dt))
                        ferryPhase=FerryPhase.Boarding;
                    break;
                case FerryPhase.Boarding:
                    if(MovePassenger(banca.position,dt))
                        ferryPhase=FerryPhase.Sailing;
                    break;
                case FerryPhase.Sailing:
                    Sail(dt);
                    break;
                case FerryPhase.Disembarking:
                    banca.rotation=Quaternion.RotateTowards(banca.rotation,Quaternion.identity,540f*dt);
                    if(MovePassenger(IslandRoads.Constrain(onVolcano?mainlandLanding:volcanoLanding,
                        openRegions,!onVolcano,out _),dt) && banca.rotation==Quaternion.identity)
                    {
                        onVolcano=!onVolcano;
                        StorePosition(juan.position);
                        ferryPhase=FerryPhase.Docked;
                        drawing.Pose(Illustrations.Key("juan","map_idle",facing));
                        UpdateUI();
                        game.Persist();
                    }
                    break;
            }
        }

        static Quaternion BancaHeading(Vector2 direction) =>
            Quaternion.Euler(0,0,Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg);

        void TurnBanca(Vector2 direction,float dt)
        {
            banca.rotation=Quaternion.RotateTowards(banca.rotation,BancaHeading(direction),540f*dt);
        }

        void Sail(float dt)
        {
            float remaining=3.0f*dt;
            Vector2 position=banca.position;
            Vector2 previous=position;
            while(nextWaterPoint>=0 && nextWaterPoint<crossingRoute.Length && remaining>0)
            {
                Vector2 target=crossingRoute[nextWaterPoint];
                Vector2 offset=target-position;
                float distance=offset.magnitude;
                if(distance>.0001f)facing=Illustrations.Direction(offset);
                if(distance>remaining)
                {
                    position=Vector2.MoveTowards(position,target,remaining);
                    break;
                }
                position=target;
                remaining-=distance;
                nextWaterPoint+=onVolcano?-1:1;
            }
            Vector2 travel=position-previous;
            if(travel.sqrMagnitude>.000001f)TurnBanca(travel,dt);
            banca.position=position;
            juan.position=position;
            drawing.Pose(Illustrations.Key("juan","map_idle",facing));
            drawing.Tick(dt);
            if(nextWaterPoint<0 || nextWaterPoint>=crossingRoute.Length)
                ferryPhase=FerryPhase.Disembarking;
        }

        public void Tick(float dt)
        {
            if(ferryPhase!=FerryPhase.Docked)
            {
                game.Input.Take("Interact");
                RideBanca(dt);
                depth.Sort(juan.position.y);
                return;
            }
            var v=game.Input.Move;
            if(interacting)
            {
                drawing.Tick(dt);
                if(drawing.Done)
                {
                    if(equipping){game.StartStory("medallion");return;}
                    equipping=true;
                    drawing.Play(Illustrations.Key("juan","equip_amulet",facing.Contains("W")?"W":"E"));
                }
            }
            else
            {
                Vector2 travelStart=juan.position;
                if(v.sqrMagnitude>.025f){facing=Illustrations.Direction(v);Walk(v*(3.5f*dt));}
                DrawTravel((Vector2)juan.position-travelStart,dt);
            }
            depth.Sort(juan.position.y);
            UpdateKeys(dt);
            if(game.Modal)return;
            if((uiClock-=dt)<=0){uiClock=.10f;UpdateUI();}
            if(interacting || !game.Input.Take("Interact"))return;
            UpdateUI();
            if(!game.Save.medallion)
            {
                if(Vector2.Distance(juan.position,Point(tree))<.54f)
                {interacting=true;drawing.Play("juan/map_interact_"+facing);}
                else game.UI.Tell("Follow the western path to the fruit tree.");
            }
            else if(ferry)
            {
                StorePosition(juan.position);
                nextWaterPoint=onVolcano?crossingRoute.Length-2:1;
                ferryPhase=FerryPhase.Approaching;
                UpdateUI();
            }
            else if(near>=0)
            {
                string id=Campaign.Stages[near];
                if(game.Save.unlockedStages.Contains(id))game.Loadout(id);
                else game.UI.Tell("Clear "+Campaign.Names[near-1]+" to open this route.");
            }
        }
        void UpdateUI()
        {
            if(ferryPhase!=FerryPhase.Docked)
            {
                ferry=false;
                if(selectedNode)selectedNode.gameObject.SetActive(false);
                game.UI.MapStatus(times[game.Save.mapState],game.Save.keys.Count,"",
                    onVolcano?"Sailing to the mainland":"Sailing to Volcano Island");
                return;
            }
            near=-1;for(int i=0;i<4;i++)if(Vector2.Distance(juan.position,Point(nodes[i]))<.95f){near=i;break;}
            bool atRiver=Vector2.Distance(juan.position,Point(nodes[2]))<.95f, atDock=Vector2.Distance(juan.position,Point(dock))<.9f;
            ferry=banca && (onVolcano ? atDock : atRiver && ((Vector2)juan.position-Point(nodes[2])).y>.18f);
            bool unlocked = near >= 0 && game.Save.unlockedStages.Contains(Campaign.Stages[near]);
            if(selectedNode)selectedNode.gameObject.SetActive(unlocked && !ferry);
            string goal=!game.Save.medallion?"Gather food and firewood at the western fruit tree.":ferry?"Cross the water by banca":near>=0?Campaign.Names[near]+(unlocked?"":"  ·  Locked"):"";
            if(game.Save.clears.Contains("river") && atRiver && !ferry)goal="Long River  ·  Walk just above the dock marker to cross.";
            if(nearbyKey>=0 && !discovered[nearbyKey])goal="A glint nearby! Stand still to uncover the key.";
            string prompt = interacting ? "" : !game.Save.medallion
                ? (Vector2.Distance(juan.position, Point(tree)) < .54f ? "Inspect" : "")
                : ferry ? "Board" : unlocked ? "Enter" : "";
            game.UI.MapStatus(times[game.Save.mapState], game.Save.keys.Count, prompt, goal);
        }
        public void DrawHud()
        {
            game.UI.Controls(false, collection: game.Collection);
            selectedNode=ChronicleUI.At(game.UI.Body,"Selected stage",Vector2.one*.5f,0,0,39,29);
            var ring=ChronicleUI.Skin(selectedNode,"joystick_ring");
            ring.preserveAspect=false;
            ring.color=ChronicleUI.Gold;
            selectedNode.gameObject.SetActive(false);
            for (int i = 0; i < badges.Length; i++)
            {
                string id = Campaign.Stages[i];
                string icon = game.Save.clears.Contains(id) ? "check" : !game.Save.unlockedStages.Contains(id) ? "lock" : "joystick_ring";
                badges[i] = ChronicleUI.At(game.UI.Body, Campaign.Names[i] + " status", Vector2.one * .5f, 0, 0, 25, 25);
                ChronicleUI.Skin(badges[i], icon);
            }
            UpdateUI();
            PlaceMarkers();
        }
    }
}
