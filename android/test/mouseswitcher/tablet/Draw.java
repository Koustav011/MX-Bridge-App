package mouseswitcher.tablet;
import android.content.Context; import android.view.InputDevice; import android.widget.RemoteViews;
/** Prints what the widget shows in several situations, for preview.py. The figures are samples. */
public class Draw {
  static Context c; static Memory m; static Tests.Sim s; static String only;
  static void fresh() { s=new Tests.Sim(); s.host=s.tablet=1; s.names=new String[]{"Bolt Receiver","My Galaxy Tab","DESKTOP-ONE"}; c=Tests.tab(s); m=new Memory(c); Job.read(c); m.rename(1,s.names[1]); }
  static void out(String name,String size,int theme,String msg,int busy,int failed) { m.choose("theme",theme); if(size.equals("wide")) out(name.replace("wide","mid"),"mid",theme,msg,busy,failed); System.out.println("VIEW "+name+" "+SwitchWidget.views(c,size,msg,busy,failed).json()); }
  static void power(int percent,int state) { Mouse.Power p=new Mouse.Power(); p.percent=percent; p.state=state; m.battery(p); }
  public static void main(String[] a) {
    for(int k=0;k<SwitchWidget.SKINS.length;k++) for(int t=1;t<3;t++){ String n=SwitchWidget.SKINS[k]+"-"+(t==1?"light":"dark"); fresh(); m.choose("skin",k); power(54,2);
      out(n+"-wide-1charging","wide",t,null,-1,-1); power(82,1); out(n+"-wide-2switching","wide",t,null,2,-1); m.sentTo(2); out(n+"-wide-3sent","wide",t,null,-1,-1); m.here(); out(n+"-wide-4failed","wide",t,"The mouse is back. Is DESKTOP-ONE asleep?",-1,2);
      power(17,1); out(n+"-wide-5low","wide",t,null,-1,-1); power(100,3); out(n+"-wide-6full","wide",t,null,-1,-1); c.p.edit().remove("percent").apply(); m.left(); out(n+"-wide-7none","wide",t,null,-1,-1); m.here(); power(54,2);
      out(n+"-tall","tall",t,null,-1,-1); out(n+"-tallnote","tall",t,"The mouse is back. Is DESKTOP-ONE asleep?",-1,2); m.rename(2,"Desktop"); m.rename(1,"Galaxy Tab"); m.rename(0,"Bolt receiver"); out(n+"-bar","bar",t,null,-1,-1); out(n+"-mini","mini",t,null,-1,-1); out(n+"-barsent","bar",t,null,2,-1); power(82,1); out(n+"-wide-8plain","wide",t,null,-1,-1);
      for(String z:new String[]{"icons","chip","card"}){ out(n+"-"+z,z,t,null,-1,-1); out(n+"-"+z+"sending",z,t,null,2,-1); m.sentTo(2); out(n+"-"+z+"sent",z,t,null,-1,-1); m.here(); power(100,3); out(n+"-"+z+"failed",z,t,"The mouse is back. Is Desktop asleep?",-1,2); power(82,1); } }
    fresh(); Context e=c; c=new Context(); m=new Memory(c); out("studio-light-wide-9setup","wide",1,null,-1,-1); m.choose("skin",2); out("iris-dark-wide-9setup","wide",2,null,-1,-1); System.exit(0); }
}
