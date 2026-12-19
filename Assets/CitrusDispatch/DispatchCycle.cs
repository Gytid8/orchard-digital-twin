using UnityEngine;

namespace CitrusDispatch
{
    [DisallowMultipleComponent]
    public sealed class DispatchCycle : MonoBehaviour
    {
        [Min(0)] public float speed = 1;
        public bool autoplay = true;
        public float startSeconds;
        public bool loop = false;
        public Transform truck, carrier, platform, lift, door;
        public Transform[] axles, cases; public Transform secondHub;
        public GameObject[] lights;
        public const float Length = 29f;
        public const float Lane = 8.45f, Park = 7.65f;
        public float Elapsed => clock;
        public bool HasDeparted => clock>=21.5f;
        public bool Finished => clock>=Length;
        public Transform gantry, slide, vacuum, ram, reel, tapeHead;
        public Transform[] incoming, load;
        public Transform pallet, previousPallet, spare;
        public Transform[] guides;
        public GameObject[] progress;
        public GameObject running, exchanging;
        const float Beat = 4f, Change = 4f, Pick = -1.30f, Drop = 1.14f, Deck = .53f;
        const float Height = .285f, High = 1.79f, Feed = .821f, Rate = .78f;
        public const int Rows = 6;
        const float Duration = Rows*Beat + Change;
        float clock;
        public void Restart() {clock = startSeconds; Sample(clock);}
        void OnEnable(){Restart();}
        void Update(){if(autoplay){clock += Time.deltaTime*speed; if (loop) clock=Mathf.Repeat(clock,Length); else clock=Mathf.Min(clock,Length); Sample(clock);}}
        static float Ease(float t,float a,float b){return Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));}
        static float Offset(int i){return (1-i)*.407f;}
        static Vector3 Target(int row,int col){return new Vector3(Drop+Offset(col),Deck+Height*(row/2),(row%2==0?.252f:-.252f));}
        void Place(Transform part,Vector3 p){part.position=transform.TransformPoint(p);}
        public void Sample(float seconds)
        {
            float h=Mathf.Clamp(seconds,0,Length);
            // Matched handoff at second 12: the moving pallet becomes the shuttle's load.
            float t=Mathf.Repeat(h+16f,Duration);
            for(int j=0;j<cases.Length;j++){
                float d=Mathf.Repeat(h*.76f+j*1.12f,cases.Length*1.12f)-7.6f;
                float arc=Mathf.Clamp((d-2.14f)/.45f,0,Mathf.PI/2);
                float x=Mathf.Min(2.14f,d)+.45f*Mathf.Sin(arc);
                float z=-.45f*(1-Mathf.Cos(arc))-Mathf.Max(0,d-2.14f-.45f*Mathf.PI/2);
                cases[j].localPosition=new Vector3(x,.821f,z);
                cases[j].localRotation=Quaternion.Euler(-90,180+arc*Mathf.Rad2Deg,0);
            }
            secondHub.localRotation=Quaternion.Euler(0,0,-h*.76f/.186f*Mathf.Rad2Deg);
            float across=Ease(h,12.15f,14.35f);
            float forward=Ease(h,14.35f,17.55f);
            float up=Ease(h,15.1f,17.35f)-Ease(h,19.35f,20.55f);
            float height=.38f+.53f*up;
            float carryX=Mathf.Lerp(5.55f,Lane,across);
            float approach=3.84f*forward-2.28f*Ease(h,19.28f,21.48f);
            float insert=Ease(h,17.66f,19.19f);
            float close=Ease(h,19.46f,21.32f);
            float dt=Mathf.Max(0,h-21.55f);
            float distance=dt<2.65f?.7f*dt*dt:4.91575f+3.71f*(dt-2.65f);
            float bend=Mathf.Clamp((distance-6.6f)/5.4f,0,1.25f);
            float beyond=Mathf.Max(0,distance-13.35f);
            float tx=Lane+5.4f*(1-Mathf.Cos(bend))+beyond*Mathf.Sin(bend);
            float tz=Park+Mathf.Min(distance,6.6f)+5.4f*Mathf.Sin(bend)+beyond*Mathf.Cos(bend);
            truck.localPosition=new Vector3(tx,0,tz);
            truck.localRotation=Quaternion.Euler(0,bend*Mathf.Rad2Deg,0);
            foreach(var a in axles)a.localRotation=Quaternion.Euler(distance/.397f*Mathf.Rad2Deg,0,0);
            door.localScale=new Vector3(1,Mathf.Lerp(.035f,1,close),1);
            lights[0].SetActive(h<21.4f);lights[1].SetActive(h>=21.4f);
            lights[2].SetActive(h<21.55f);
            carrier.localPosition=new Vector3(carryX,0,approach);
            platform.localPosition=Vector3.up*height;
            lift.localPosition=new Vector3(0,(height+.148f)/2,0);
            lift.localScale=new Vector3(.84f,height-.23f,.77f);
            previousPallet.gameObject.SetActive(h>=12);
            Vector3 cargo=new Vector3(carryX,height,approach+1.6f*insert);
            if(h>=19.19f) cargo=truck.localPosition+truck.localRotation*new Vector3(0,.91f,-2.21f);
            previousPallet.localPosition=cargo;previousPallet.localRotation=truck.localRotation;
            int row=Mathf.Min((int)(t/Beat),Rows-1);
            float s=t-row*Beat, swap=t-Beat*Rows;
            float leave=Ease(swap,0,3.9f);
            float dx=(5.55f-Drop)*leave;
            Vector3 end=Target(row,1);
            float travel=Ease(s,1.25f,2.12f)-Ease(s,3.12f,3.99f);
            float down=Ease(s,0,.53f)-Ease(s,.68f,1.25f);
            float release=Ease(s,2.12f,2.62f)-Ease(s,2.76f,3.12f);
            Vector3 grip=new Vector3(Mathf.Lerp(Pick,Drop,travel),High-(High-Feed)*down-(High-end.y)*release,end.z*travel);
            Place(gantry,new Vector3(0,3.358f,grip.z));
            Place(slide,new Vector3(grip.x,3.477f,grip.z));
            Place(vacuum,grip+Vector3.up*(Height+.255f));
            float bottom=grip.y+Height+.325f;
            foreach(var r in guides){
                float x=(r==guides[0]?-.167f:.167f);
                Place(r,new Vector3(grip.x+x,(bottom+3.34f)/2,grip.z));
                r.localScale=new Vector3(.073f,(3.34f-bottom)*.5f,.073f);
            }
            Place(ram,new Vector3(grip.x,(bottom+3.4f)*.5f,grip.z));
            ram.localScale=new Vector3(.142f,(3.4f-bottom)*.5f,.142f);
            Place(pallet,new Vector3(Drop+dx,.38f,0));
            
            Place(spare,new Vector3(Drop,.38f,Mathf.Lerp(1.55f,0,Ease(swap,2.05f,4f))));
            for(int i=0;i<load.Length;i++){
                int r=i/3; int col=i%3;
                bool visible=r<=row;
                if(load[i].gameObject.activeSelf!=visible)load[i].gameObject.SetActive(visible);
                if(visible){
                    Vector3 pt=Target(r,col)+Vector3.right*dx;
                    if(r==row && s<2.62f) pt=(s<.68f ? new Vector3(Pick,Feed,0) : grip)+Vector3.right*Offset(col);
                    Place(load[i],pt);
                }
            }
            // Cross the infeed once per row. Pause between the last pick and the pallet exchange.
            float belt=t-Mathf.Clamp(t-(Rows-1)*Beat-1.3f,0,Change);
            float advance=belt-row*Beat;
            float pulse=0;
            for(int i=0;i<incoming.Length;i++){
                float stop=Pick+Offset(i%3);
                float x=stop-Mathf.Max(0,((1+i/3)*Beat-advance)*Rate-(2-i%3)*.48f);
                bool show=x>-9.32f;
                if(incoming[i].gameObject.activeSelf!=show)incoming[i].gameObject.SetActive(show);
                Place(incoming[i],new Vector3(x,Feed,0));
                pulse=Mathf.Max(pulse,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.3f,Mathf.Abs(x+7.398f))));
            }
            reel.localRotation=Quaternion.Euler(0,0,-belt*Rate/.186f*Mathf.Rad2Deg);
            Place(tapeHead,new Vector3(-7,1.15f+.006f*pulse,0));
            for(int i=0;i<progress.Length;i++)progress[i].SetActive(t>=i*Beat+2.62f);
            running.SetActive(swap<0);exchanging.SetActive(swap>=0);
        }
    }
}
