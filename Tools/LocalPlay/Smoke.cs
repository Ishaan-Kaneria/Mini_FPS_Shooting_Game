using System.Collections;
using UnityEngine;
public sealed partial class LocalPlay
{
    IEnumerator Start(){
        player.Interact.Add(this);
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-localSmoke")<0)yield break;
        Application.targetFrameRate=20;
        float end=Time.realtimeSinceStartup+28;
        while((!court||!cabinet||serial<1||KesarSave.Placing)&&Time.realtimeSinceStartup<end)yield return null;
        Debug.Log($"[LocalPlay] smoke court {court!=null} cabinet {cabinet!=null} traffic {serial}");
        if(!court||!cabinet||serial<1){Application.Quit(2);yield break;}
        jumping=true;
        yield return new WaitForSeconds(1);
        var car=roads[0].car;
        foreach(var r in roads)if(r.car){car=r.car;break;}
        charge=.6f; Shoot();
        var start=car.transform.position;
        yield return new WaitForSeconds(1.5f);
        var dist=(start-car.transform.position).magnitude;
        Debug.Log($"[LocalPlay] court feet {court.InverseTransformPoint(transform.position)} movement {dist} cars {DrivableCar.All.Count}");
        var sun=KesarWorld.Instance.sun;
        bool sunOn=sun && sun.enabled;
        var sky=RenderSettings.ambientSkyColor;
        Arcade(true);yield return null; bool ok=player.Paused && game!=null && (!sun||!sun.enabled) && view.enabled && !player.eye.enabled;
        for(int i=0;i<240;i++)Fight(.05f,Vector2.zero,false,true);
        Debug.Log($"[LocalPlay] baskets {baskets} wave {game.wave} kills {game.kills}");
        ok=ok && baskets==1 && game.wave>=2;
        Restart(); game.crowd[0].p=new Vector2(.35f,0);
        Fight(.016f,Vector2.zero,false,false);ok=ok && game.lost;
        Restart();ok=ok && !game.lost && game.kills==0;
        Arcade(false);
        ok=ok && (!sun||sun.enabled==sunOn) && RenderSettings.ambientSkyColor==sky && player.eye.enabled && !yard.gameObject.activeSelf;
        ok=ok && !player.Paused && onCourt && dist>.1f;
        Debug.Log("[LocalPlay] smoke "+(ok?"PASS":"FAIL"));
        Application.Quit(ok?0:3);
    }
}
