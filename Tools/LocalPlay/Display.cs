using UnityEngine;
public sealed partial class LocalPlay
{
    const uint Ink=0x091523, Mint=0x65ffca, Cream=0xffefd3, Fire=0xff7855;
    GUIStyle style;
    void RectInk(float x,float y,float w,float h,uint c){
        GUI.color=RGB(c);GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
    }
    void Word(float x,float y,string s,int size,uint c){
        if(style==null) style=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold};
        style.fontSize=size;style.normal.textColor=RGB(c);GUI.color=Color.white;
        GUI.Label(new Rect(x,y,1240-x,size*1.6f),s,style);
    }
    Texture2D circle;
    void Dot(float x,float y,float r,uint color){
        if(!circle){
            circle=new Texture2D(32,32,TextureFormat.RGBA32,false);
            for(int i=0;i<32;i++)for(int j=0;j<32;j++)
                circle.SetPixel(i,j,new Color(1,1,1,Mathf.Clamp01(15.9f-new Vector2(i-15.5f,j-15.5f).magnitude)));
            circle.Apply();
        }
        GUI.color=RGB(color);GUI.DrawTexture(new Rect(x-r,y-r,r*2,r*2),circle);
    }
    void Arena(){
        RectInk(23,23,316,83,Ink);RectInk(23,23,4,83,Fire);
        Word(40,32,"LAST SIGNAL    /    WAVE "+game.wave,20,Fire);
        Word(40,65,game.kills+" DOWN      "+game.crowd.Count+" IN YARD",18,Cream);
        Word(998,34,"ONE TOUCH ENDS THE RUN",17,Cream);
        uint cross=hitFlash>0?Fire:Cream;
        for(int i=-1;i<=1;i+=2){
            RectInk(639,356+i*12,2,8,cross);RectInk(636+i*12,359,8,2,cross);
        }
        Dot(640,360,2,cross);
        if(game.Nearest() is Horde.Walker z){
            var d=z.p-game.player;
            var angle=Mathf.Atan2(d.x,d.y)-yaw*Mathf.Deg2Rad;
            Dot(640+Mathf.Sin(angle)*56,360-Mathf.Cos(angle)*56,6,Ink);
            Dot(640+Mathf.Sin(angle)*56,360-Mathf.Cos(angle)*56,4,d.magnitude<6?Fire:Mint);
            Word(574,430,"NEAREST  "+d.magnitude.ToString("0.0")+" m",15,Cream);
        }
        RectInk(26,656,890,43,Ink);
        Word(42,664,"WASD   Move       Mouse   Aim / fire       Space   Assisted fire       R   Restart       F8   Exit",17,Cream);
        if(game.rest>0)Word(500,192,"YARD CLEAR   /   NEXT WAVE",20,Mint);
        if(game.lost){
            RectInk(372,250,536,202,Ink);RectInk(372,250,536,5,Fire);
            Word(408,277,"OVERRUN",40,Fire);
            Word(410,346,"Wave "+game.wave+"   /   "+game.kills+" kills   /   "+(int)game.seconds+" s",24,Cream);
            Word(410,398,"R   Try again        F8   Back to Kesar",19,Mint);
        }
    }
    void Guide(){
        Launch(preview);
        // Use the live integrator for both projected dots and the side elevation.
        Vector3 origin=preview.p;
        var hoop=HoopShot.Rim-origin;hoop.y=0;
        float scale=Mathf.Min(42,234/Mathf.Max(4.6f,hoop.magnitude+1));
        RectInk(32,290,310,212,Ink);RectInk(32,290,310,3,Mint);
        Word(49,301,"SHOT PATH    /    "+hoop.magnitude.ToString("0.0")+" m",16,Cream);
        RectInk(48,475,278,2,0x446174);
        float hx=59+hoop.magnitude*scale,hy=475-3.05f*scale;
        RectInk(hx+10,hy-25,4,31,Cream);RectInk(hx-10,hy,22,3,Fire);
        RectInk(hx+14,hy-3,2,475-hy,0x446174);
        Dot(59,475-origin.y*scale,7,0xf97a29);
        float oldY=origin.y;
        for(int i=1;i<=38;i++){
            preview.Step(.043f);
            var q=preview.p;var d=q-origin;d.y=0;
            float x=59+d.magnitude*scale, y=475-q.y*scale;
            if(x<324&&y>331)Dot(x,y,2.25f,preview.made?Mint:Cream);
            var v=player.eye.WorldToViewportPoint(court.TransformPoint(q));
            if(v.z>.32f&&v.y<.99f&&v.y>0&&v.x>0&&v.x<1){
                float px=v.x*1280,py=(1-v.y)*720,r=Mathf.Clamp(9/v.z,3,6);
                Dot(px,py,r+1.5f,Ink);Dot(px,py,r,preview.made?Mint:0xffffff);
            }
            if(q.y<.17f || (oldY<.43f && q.y>oldY))break;
            oldY=q.y;
        }
        float target=HoopShot.Target(hoop.magnitude);
        RectInk(362,550,556,114,Ink);RectInk(362,550,4,114,Mint);
        Word(384,558,"POWER   "+(charge*100).ToString("0")+"%",22,Cream);
        Word(666,562,preview.made?"ON TARGET":charge<target-.036f?"SHORT":charge>target+.036f?"LONG":"ADJUST AIM",18,preview.made?Mint:Fire);
        for(int i=0;i<50;i++)RectInk(386+i*10.1f,599,8,16,i>=charge*50?0x334559u:i<25?0x53c7f8u:i<37?Mint:0xff9256u);
        RectInk(386+505*target-17,619,34,4,Mint);
        RectInk(384+505*charge,594,4,25,Cream);
        Word(385,630,"Hold F, release to shoot    /    Scroll or − + tune, click to fire",16,Cream);
    }
    void OnGUI(){
        if(!player||Event.current.type!=EventType.Repaint|| (game==null && player.Paused))return;
        var old=GUI.matrix;var color=GUI.color;
        GUI.matrix=Matrix4x4.Scale(new Vector3(Screen.width/1280f,Screen.height/720f,1));
        if(game!=null)Arena();
        else if(onCourt){
            RectInk(816,20,440,55,Ink);RectInk(816,20,5,55,Mint);
            Word(832,34,"POL COURT     "+(2*baskets)+" PTS     "+baskets+" / "+attempts+"     STREAK "+streak,18,Mint);
            if(held)Guide();
            else if(!flying)Word(425,562,"G   Take ball       F7   Free throw line",18,Mint);
        }else if(!DrivableCar.Driving){
            RectInk(858,20,402,40,Ink);RectInk(858,20,4,40,Mint);
            Word(873,27,"F6  Car      F7  Hoops      F8  Last Signal",17,Mint);
        }
        GUI.matrix=old;GUI.color=color;
    }
}
