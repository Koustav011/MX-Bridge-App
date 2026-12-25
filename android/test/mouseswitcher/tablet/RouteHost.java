package mouseswitcher.tablet;
import android.appwidget.AppWidgetManager; import android.bluetooth.*; import android.content.*; import android.view.InputDevice; import android.widget.RemoteViews; import java.io.*; import java.util.*;
/** Up to three Android devices for the route tests: the app's real code behind stand-ins for Android, and a made-up mouse in another program.
 *  Reads one command a line, asks for the mouse's answers with "tx", and ends every command with "ok" and what the widget shows. */
public class RouteHost {
  static final BufferedReader in=new BufferedReader(new InputStreamReader(System.in)); static final PrintStream out=System.out; static long at; static final long start=1798243200000L;
  static synchronized String ask(String s){ out.println(s); out.flush(); try{ return in.readLine(); }catch(IOException e){ throw new RuntimeException(e); } }
  static String hex(byte[] b){ StringBuilder s=new StringBuilder(); for(byte x:b) s.append(String.format("%02x",x)); return s.toString(); }
  static byte[] bytes(String h){ byte[] b=new byte[h.length()/2]; for(int i=0;i<b.length;i++) b[i]=(byte)Integer.parseInt(h.substring(i*2,i*2+2),16); return b; }

  static class Radio implements BluetoothDevice.Radio { String id; volatile boolean near, blocked; int plain=-1;
    public boolean near(){return near;} public boolean hasService(){return true;} public boolean blocked(){return blocked;} public int failFirst(){return 0;} public boolean lateDrop(){return false;} public int plain(){return plain;}
    public byte[] message(byte[] m){ String r=ask("tx "+id+" "+hex(m)); if(r.equals("gone")){ near=false; return null; } if(r.equals("-")||r.equals("fail")) return null; return bytes(r.split(",")[0]); } }
  static class Later { long when; Runnable what; Device of; }
  static class Device { Context c; Radio r; BluetoothDevice d; int width; RemoteViews last; }
  static final List<Later> later=new ArrayList<Later>(); static Device now;
  static final AppWidgetManager W=AppWidgetManager.getInstance(null);

  static Device make(String id,boolean phone){ Device x=new Device(); x.c=new Context(); x.r=new Radio(); x.r.id=id; x.d=new BluetoothDevice("MX Master 3S","M"+id,x.r); x.c.b.a.bonded.add(x.d); x.c.in.d=null; x.width=phone?390:800; return x; }
  static void settle() throws Exception { long end=System.nanoTime()+20000000000L; do Thread.sleep(1); while(BroadcastReceiver.open.get()>0&&System.nanoTime()<end); if(BroadcastReceiver.open.get()>0) throw new RuntimeException("never finished"); }
  static void event(Device x,String what){ Intent i=new Intent().setAction(what); i.device=x.d; new Comings().onReceive(x.c,i); }
  static void due(Device only) throws Exception { while(true){ Later next=null; for(Later l:later) if(l.when<=at&&l.of==only&&(next==null||l.when<next.when)) next=l; if(next==null) return; later.remove(next); next.what.run(); settle(); } }

  static String show(Device x){ RemoteViews v=x.last==null?null:x.last.land==null?x.last:x.last.land; Memory m=new Memory(x.c); StringBuilder s=new StringBuilder("ok {\"place\":\""+new String[]{"Unknown","Here","Sent","Silent"}[m.place()]+"\",\"this\":"+m.thisSlot()+",\"active\":"+m.active()+",\"looks\":[");
    for(int i=1;i<4;i++){ s.append(i>1?",":""); if(v==null||!Integer.valueOf(0).equals(v.get("r"+i,"visible"))){ s.append("null"); continue; }
      String look="?"; if(is(v,"r"+i+"_on")) look="Connected"; else if(is(v,"r"+i+"_sent")) look="Sent"; else if(is(v,"r"+i+"_off")) look=is(v,"r"+i+"_off_warn")?"Failed":is(v,"r"+i+"_off_wait")?"Switching":"None"; s.append('"').append(look).append('"'); }
    Object note=v!=null&&is(v,"note")?v.get("note","text"):android.widget.Toast.last; boolean stale=m.percent()>=0&&m.stale();
    return s.append("],\"message\":").append(Profile.Json.quote(String.valueOf(note))).append(",\"told\":").append(Profile.Json.quote(x.c.n.told.isEmpty()?"":x.c.n.told.get(x.c.n.told.size()-1))).append(",\"percent\":"+m.percent()+",\"charging\":"+(m.power()==Mouse.Power.CHARGING)+",\"stale\":"+stale+",\"open\":"+BluetoothGatt.open+",\"replies\":"+BluetoothGatt.replies+"}").toString(); }
  static boolean is(RemoteViews v,String id){ return Integer.valueOf(0).equals(v.get(id,"visible")); }

  public static void main(String[] a) throws Exception {
    BluetoothGatt.stepMs=0; final Map<String,Device> all=new HashMap<String,Device>(); W.size.m.put("mw",0);
    Clock.source=new Clock(){ long millis(){return start+at;} boolean later(Runnable what,long ms){ Later l=new Later(); l.when=at+ms; l.what=what; l.of=now; synchronized(later){ later.add(l); } return true; } };
    for(String l;(l=in.readLine())!=null;){ String[] c=l.split(" "); String id=c.length>1?c[1]:""; Device x=all.get(id); String answer;
      try { if(c[0].equals("quit")) System.exit(0);
        if(c[0].equals("clear")){ all.clear(); later.clear(); W.all.clear(); answer="ok {}"; }
        else if(c[0].equals("time")){ at=Long.parseLong(id); answer="ok {}"; }
        else { if(c[0].equals("new")){ x=make(id,c[2].equals("phone")); all.put(id,x); }
          now=x; android.content.res.Configuration.width=x.width; W.all.clear(); android.widget.Toast.last="";
          if(c[0].equals("check")){ x.r.near=true; x.c.in.d=new InputDevice(); Job.read(x.c); SwitchWidget.show(x.c,null,-1); }
          else if(c[0].equals("near")){ x.r.near=c[2].equals("1"); x.c.in.d=x.r.near?new InputDevice():null; event(x,x.r.near?"up":"down"); }
          else if(c[0].equals("tick")) due(x);
          else if(c[0].equals("battery")) new Taps().onReceive(x.c,new Intent().putExtra("slot",-1));
          else if(c[0].equals("tap")) for(String t:c[2].split(",")) new Taps().onReceive(x.c,new Intent().putExtra("slot",Integer.parseInt(t)));
          else if(c[0].equals("bluetooth")) x.c.b.a.on=c[2].equals("1"); else if(c[0].equals("permission")) x.c.granted=c[2].equals("1"); else if(c[0].equals("block")) x.r.blocked=c[2].equals("1");
          else if(c[0].equals("restart")){ new Restart().onReceive(x.c,new Intent()); }
          settle(); if(!W.all.isEmpty()) x.last=W.all.get(W.all.size()-1); answer=show(x); }
      } catch(Throwable t){ StringWriter w=new StringWriter(); t.printStackTrace(new PrintWriter(w)); answer="bad "+w.toString().replace("\n"," | "); }
      out.println(answer); out.flush(); } } }
