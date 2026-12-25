package mouseswitcher.tablet;
import android.appwidget.AppWidgetManager; import android.bluetooth.*; import android.content.*; import android.view.InputDevice; import android.widget.RemoteViews; import java.util.*;
/** What version 2 added on the tablet. */
class More {
  static final AppWidgetManager W=AppWidgetManager.getInstance(null);
  static void eq(Object a,Object b,String w){ Tests.eq(a,b,w); }
  static void size(int mw,int xh,int xw,int mh){ W.size.m.put("mw",mw);W.size.m.put("xh",xh);W.size.m.put("xw",xw);W.size.m.put("mh",mh); }
  static Mouse.Power P(int f,int... d){ return Mouse.Power.of(f,Arrays.copyOf(d,16)); }
  static void tap(Context c,int slot) { new Taps().onReceive(c,new Intent().putExtra("slot",slot)); }
  static void calm(final long ms) throws Exception { Thread.sleep(ms); }
  static void run() throws Exception {
    eq(P(0x1004,54,4,0).percent,54,"percent"); eq(P(0x1004,54,4,0).state,Mouse.Power.IN_USE,"in use"); eq(P(0x1004,54,4,2).state,Mouse.Power.CHARGING,"slow charging"); eq(P(0x1004,0,8,3).percent,100,"complete"); eq(P(0x1004,97,8,3).percent,97,"a figure is kept"); eq(P(0x1004,0,2,0).percent,-1,"no figure"); eq(P(0x1004,200,0,9),null,"nonsense"); eq(P(0x1004,50,4,4).state,Mouse.Power.PROBLEM,"charging error"); eq(P(0x1000,50,4,4).state,Mouse.Power.CHARGING,"older mice");
    StringBuilder t=new StringBuilder(); Alerts g=new Alerts(0,false); for(int p:new int[]{60,25,21,20,19,20,15,11,10,9,10,5}){int x=g.next(p,1);if(x>0)t.append(x).append('@').append(p).append(' ');} eq(t.toString().trim(),"1@20 2@10","one warning each"); eq(g.next(12,2),0,"quiet on the cable"); eq(g.next(100,3),3,"full"); eq(g.next(100,3),0,"full once"); eq(g.next(18,1),1,"low again after a charge");

    // reading the battery
    Tests.Sim s=new Tests.Sim(); Context c=Tests.tab(s); Memory m=new Memory(c); size(900,300,900,300);
    Job.read(c); eq(m.percent(),54,"read with the check"); eq(m.stale(),false,"fresh"); s.percent=53; s.state=1; eq(Job.battery(c),true,"read again"); eq(m.percent()+"/"+m.power(),"53/2","charging"); eq(s.moves.size(),0,"reading never switches"); eq(BluetoothGatt.replies,0,"replies off again"); eq(BluetoothGatt.open,0,"closed");
    s.noPower=true; s.plain=61; Job.battery(c); eq(m.percent()+"/"+m.power(),"61/0","the plain Bluetooth percentage, charging unknown"); s.plain=-1; eq(Job.battery(c),false,"nothing reported"); eq(m.percent(),61,"last one kept"); s.noPower=false; s.oldPower=true; s.percent=40; Job.battery(c); eq(m.percent(),40,"older report"); s.oldPower=false; s.state=0; Job.battery(c); eq(m.power(),1,"off the cable");
    int asked=s.asked; s.host=0; c.in.d=null; eq(Job.battery(c),false,"away: not asked"); eq(s.asked,asked,"no message"); m.left(); eq(m.stale(),true,"away: an older reading"); s.host=2; c.in.d=new InputDevice(); m.here();

    // when to read
    c.p.edit().putLong("readAt",System.currentTimeMillis()-31*60000L).apply(); eq(Battery.due(m),true,"due after 30 minutes"); m.choose("refresh",60); eq(Battery.due(m),false,"not at 60"); m.choose("refresh",0); eq(Battery.due(m),false,"only on arrival"); m.choose("refresh",-1); int before=s.asked; Battery.soon(c,0); calm(300); eq(s.asked,before,"off means off"); m.choose("refresh",30); Battery.soon(c,0); calm(700); eq(s.asked,before+1,"read on arrival"); Battery.soon(c,0); calm(300); eq(s.asked,before+1,"not twice in a minute");
    s.percent=19; Battery.read(c); s.percent=18; Battery.read(c); eq(c.n.told,"[Mouse battery is low: 19% left. Plug it in when you can.]","one warning"); m.choose("critical",0); m.choose("low",0); s.percent=9; Battery.read(c); eq(c.n.told.size(),1,"none when switched off"); m.reset(); eq(m.on("critical",true),true,"reset"); eq(m.name(0),"DESKTOP-ONE","reset keeps names");

    // a tap during a reading: the switch goes first
    s.percent=54; s.slow=600; final Context k=c; Thread r=new Thread(new Runnable(){public void run(){Job.battery(k);}}); r.start(); calm(250); s.slow=0; long at=System.nanoTime(); eq(Job.switchTo(c,0),null,"switch during a reading"); eq((System.nanoTime()-at)/1000000<2500,true,"without a long wait: "+(System.nanoTime()-at)/1000000+" ms"); r.join(); eq(s.moves,"[0]","one switch"); eq(BluetoothGatt.replies,0,"replies off after that"); eq(BluetoothGatt.open,0,"all closed after that");

    // the widget: sent is not connected
    SwitchWidget.show(c,null,-1); RemoteViews v=W.last; eq(v.layout,"w_wide_auto","layout"); eq(v.get("r1_sent","visible"),0,"shown as sent"); eq(v.get("r1_on","visible"),8,"not as connected"); eq(v.get("percent_quiet","text"),"9%","the cut-short reading invents nothing; the last one is quiet"); eq(v.get("battery_icon","image"),"bat_stale_auto","and marked"); eq(((String)v.get("r1_sent","says")).contains("can't see whether it arrived"),true,"and says so");
    // nobody took it: back in 5 seconds
    s.host=2; Comings.arrived(c,60000); v=W.last; eq(v.get("note","text"),"The mouse is back. Is DESKTOP-ONE asleep?","explains"); eq(v.get("r1_off_warn","visible"),0,"marked as failed"); eq(v.get("r3_on","visible"),0,"connected here"); c.p.edit().putLong("sentAt",0L).putInt("place",Memory.SENT).apply(); Comings.arrived(c,60000); eq(W.last.get("note","visible"),8,"a normal return says nothing");
    // taps
    int n=s.moves.size(); W.all.clear(); tap(c,1); tap(c,0); tap(c,1); calm(900); eq(s.moves.subList(n,s.moves.size()),"[1]","three taps, one switch"); eq(W.all.get(0).get("r2_off_wait","visible"),0,"waiting shown at once"); eq(W.all.get(0).get("r3_on","visible"),0,"still connected here meanwhile"); eq(W.last.get("r2_sent","visible"),0,"then sent"); s.host=2; m.here(); s.refuse=true; tap(c,1); calm(4200); eq(W.last.get("note","text"),"The mouse didn't switch. Tap again","refused"); eq(W.last.get("r2_off_warn","visible"),0,"refused: marked"); s.refuse=false;
    s.percent=72; W.all.clear(); tap(c,-1); calm(700); eq(W.all.get(0).get("status_quiet","text"),"Reading\u2026","battery tap"); eq(W.last.get("percent_ink","text"),"72%","new figure"); eq(W.last.get("status_quiet","text"),"On battery","in words");
    // sizes and themes
    size(420,600,900,200); m.choose("theme",Memory.DARK); SwitchWidget.show(c,null,-1); eq(W.last.land.layout+" "+W.last.port.layout,"w_wide_dark w_tall_dark","one for each way up"); for(String z:new String[]{"wide","mid","tall","bar","mini"}) for(int th=0;th<3;th++) for(int busy=-2;busy<3;busy++){ m.choose("theme",th); SwitchWidget.views(c,z,busy==0?"A message":null,busy,busy==1?2:-1); } eq(true,true,"every layout has every view it needs");
    eq(SwitchWidget.size(600,230)+SwitchWidget.size(460,190)+SwitchWidget.size(300,300)+SwitchWidget.size(560,80)+SwitchWidget.size(300,90)+SwitchWidget.size(0,0),"widemidtallbarminiwide","sizes"); m.choose("theme",0);
    // clear space above and below
    eq(SwitchWidget.gap("mid",215,20)+" "+SwitchWidget.gap("mid",190,20)+" "+SwitchWidget.gap("mid",176,20)+" "+SwitchWidget.gap("tall",246,20)+" "+SwitchWidget.gap("bar",56,20)+" "+SwitchWidget.gap("wide",0,20)+" "+SwitchWidget.gap("mid",400,0),"20 20 13 8 0 20 0","space gives way before the rows do");
    size(420,600,480,215); SwitchWidget.show(c,null,-1); eq(W.last.land.layout+" "+W.last.land.get("background","top")+" "+W.last.land.get("background","bottom"),"w_mid_auto 40 40","20 dp at density 2"); eq(W.last.port.get("background","top"),40,"upright too"); m.choose("gap",0); SwitchWidget.show(c,null,-1); eq(W.last.land.get("background","top"),0,"none if you say so"); m.reset(); SwitchWidget.show(c,null,-1); eq(W.last.land.get("background","top"),40,"reset");
    c.p.edit().putString("name2","").apply(); eq(m.name(2),"Tablet","a mouse without names");
    Context fresh=new Context(); SwitchWidget.show(fresh,null,-1); W.size.m.clear(); SwitchWidget.show(fresh,null,-1); eq(W.last.get("setup","visible"),0,"asks to be set up"); eq(W.last.get("rows","visible"),8,"no devices yet"); eq(W.last.get("percent_quiet","text"),"--%","no figure invented");
    eq(m.icon(2)+""+m.icon(0),"12","icons guessed"); m.rename(0,"Bolt receiver"); eq(m.icon(0),0,"receiver icon"); m.icon(0,2); eq(m.icon(0),2,"your own icon");
    eq(BluetoothGatt.replies,0,"mouse left as it was found, at the very end");
  }
}
