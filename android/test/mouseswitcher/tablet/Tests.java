package mouseswitcher.tablet;
import android.bluetooth.*; import android.content.Context; import android.view.InputDevice; import java.util.*;
/** A simulated MX Master 3S on the tablet, behind stand-ins for Android's Bluetooth classes. */
public class Tests {
  static class Sim implements BluetoothDevice.Radio {
    int host=2, tablet=2, busy, fail; boolean service=true, asleep, refuse, stuck, block, late, noNames, noPower, oldPower; int percent=54, state=0, plain=-1, slow=0, asked; List<Integer> moves=new ArrayList<Integer>(); String[] names={"DESKTOP-ONE","SECOND-PC-WITH-A-LONG-NAME","Galaxy Tab"}; boolean[] paired={true,true,true};
    public boolean near(){return host==tablet&&!asleep;} public boolean hasService(){return service;} public boolean blocked(){return block;} public int failFirst(){return fail;} public boolean lateDrop(){return late;} public int plain(){return plain;}
    byte[] err(byte[] q,int c){byte[] r=new byte[18];r[0]=(byte)0xFF;r[1]=q[0];r[2]=q[1];r[3]=(byte)c;return r;}
    public byte[] message(byte[] q){ if(q.length!=18) throw new RuntimeException("length "+q.length); byte[] r=new byte[18]; r[0]=q[0];r[1]=q[1]; int fn=(q[1]&0xFF)>>4;
      if(busy>0){busy--;return err(q,8);}
      if(q[0]==0){int f=(q[2]&0xFF)<<8|q[3]&0xFF; r[2]=(byte)(f==0x1814?10:f==0x1815&&!noNames?11:f==0x1004&&!noPower&&!oldPower?8:f==0x1000&&oldPower?9:0); return r;}
      if(q[0]==8||q[0]==9){ asked++; if(slow>0) try{Thread.sleep(slow);}catch(InterruptedException e){} r[2]=(byte)percent;r[3]=4;r[4]=(byte)state; if(q[0]==8&&fn==0){r[2]=15;r[3]=3;r[4]=0;} return r; }
      if(q[0]==10){ if(fn==0){r[2]=3;r[3]=(byte)host;return r;} if(refuse) return err(q,2); moves.add((int)q[2]); if(!stuck) host=q[2]; return null; }
      if(q[0]==11){ if(fn==0){r[2]=3;r[4]=3;r[5]=(byte)host;return r;} byte[] n=names[q[2]].getBytes(); r[2]=q[2];
        if(fn==1){r[3]=(byte)(paired[q[2]]?1:0);r[6]=(byte)n.length;return r;} r[3]=q[3]; System.arraycopy(n,q[3],r,4,Math.min(14,n.length-q[3])); return r; }
      return err(q,7); } }
  static int good,bad; static void eq(Object a,Object b,String w){ if(String.valueOf(a).equals(String.valueOf(b))) good++; else {bad++;System.out.println("FAIL "+w+": got "+a+", want "+b);} }
  static Context tab(Sim s){ Context c=new Context(); c.b.a.bonded.add(new BluetoothDevice("Galaxy Buds","B",new Sim())); c.b.a.bonded.add(new BluetoothDevice("MX Master 3S","M",s)); c.in.d=s.near()?new InputDevice():null; return c; }
  static void until(java.util.concurrent.Callable<Boolean> c,int ms) throws Exception { long e=System.nanoTime()+ms*1000000L; while(!c.call()&&System.nanoTime()<e) Thread.sleep(10); }
  /** The mouse calls for 5 seconds and goes back unless the tablet answers, as on the real tablet. */
  static void ears() throws Exception {
    final Sim s=new Sim(); s.host=0; final Context c=tab(s); c.b.a.bonded.add(new BluetoothDevice("MX Master 3S","OLD-PAIRING",new Sim(){public boolean near(){return false;}})); final Memory m=new Memory(c); final int[] drawn={0};
    BluetoothGatt.giveUpMs=700; Ear ear=new Ear(c,new Ear.Screen(){public void changed(){drawn[0]++;} public void here(){m.here();drawn[0]++;}}); ear.start(); Thread.sleep(1700); eq(m.place(),Memory.UNKNOWN,"quiet while away");
    for(int round=1;round<=2;round++){ long t=System.nanoTime(); final int before=round; s.host=2; until(new java.util.concurrent.Callable<Boolean>(){public Boolean call(){return Diary.read(c).split("linked after").length>before;}},5000);
      eq((System.nanoTime()-t)/1000000<1500,true,"answered in time, round "+round); c.in.d=new InputDevice(); until(new java.util.concurrent.Callable<Boolean>(){public Boolean call(){return m.place()==Memory.HERE;}},3000); eq(m.place(),Memory.HERE,"pointer noticed, round "+round);
      s.host=0; c.in.d=null; until(new java.util.concurrent.Callable<Boolean>(){public Boolean call(){return m.place()==Memory.AWAY;}},3000); eq(m.place(),Memory.AWAY,"leaving noticed, round "+round); Thread.sleep(300); }
    ear.stop(); int at=drawn[0]; s.host=2; Thread.sleep(500); eq(drawn[0],at,"silent after stop"); eq(at,4,"widget redrawn each time"); System.out.println(Diary.read(c));
    for(int i=0;i<60;i++) Diary.add(c,"line "+i); eq(Diary.read(c).split("\n").length,40,"diary stays short"); }
  public static void main(String[] a) throws Exception {
    eq(Arrays.toString(Mouse.message(10,1,9,1)),"[10, 25, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]","switch message, 18 bytes");
    Sim s=new Sim(); Context c=tab(s); Memory m=new Memory(c);
    eq(m.known(),false,"starts unknown"); Job.Report r=Job.read(c); eq(r.ready,true,"check ready"); System.out.println(r.text);
    eq(s.moves.size(),0,"check never switches"); eq(m.thisSlot(),2,"this channel"); eq(m.active(),2,"lit"); eq(m.name(1),"SECOND-PC-WITH-A-LONG-NAME","long name in pieces"); eq(m.name(2),s.names[2],"the name in the mouse, also for this tablet"); eq(m.address(),"M","remembers the mouse");
    m.rename(0," Office "); eq(m.name(0),"Office","renamed"); eq(m.shown(0)&&m.shown(1)&&m.shown(2),true,"three buttons");
    eq(Job.switchTo(c,2),"The mouse is already on "+s.names[2],"already here"); eq(s.moves.size(),0,"no move needed");
    long t=System.nanoTime(); eq(Job.switchTo(c,0),null,"moved"); eq(s.host,0,"mouse on PC 1"); eq(m.active(),0,"PC 1 lit"); System.out.println("switch took "+(System.nanoTime()-t)/1000000+" ms (simulated radio)");
    m.left(); eq(m.active(),0,"leaving after a send keeps it lit"); c.in.d=null; eq(Job.switchTo(c,1),"The mouse isn't on this tablet","cannot pull"); eq(s.moves.size(),1,"one move in all");
    s.host=2; m.here(); eq(m.active(),2,"back"); m.left(); eq(m.active(),-1,"asleep is not a guess"); m.here(); c.in.d=new InputDevice();
    s.busy=2; eq(Job.switchTo(c,1),null,"busy retried"); eq(s.host,1,"PC 2"); s.host=2; s.fail=1; eq(Job.switchTo(c,1),null,"first connection fails, second works"); s.fail=0;
    s.host=2; s.late=true; eq(Job.switchTo(c,0),null,"leaves without a word"); eq(m.active(),0,"still knows"); s.late=false;
    s.host=2; s.refuse=true; eq(Job.switchTo(c,0),"The mouse didn't switch. Tap again","refusal"); s.refuse=false; s.stuck=true; eq(Job.switchTo(c,0),"The mouse didn't switch. Tap again","stuck"); s.stuck=false;
    s.block=true; eq(Job.switchTo(c,0),"Android blocked the switch. Open the app","blocked"); eq(Job.read(c).text.contains("BLUETOOTH_PRIVILEGED"),true,"report names the block"); s.block=false;
    c.granted=false; eq(Job.switchTo(c,0),"Open the app and allow Bluetooth","permission"); c.granted=true; c.b.a.on=false; eq(Job.switchTo(c,0),"Bluetooth is off","off"); eq(Job.read(c).text.startsWith("Bluetooth is off"),true,"off, check"); c.b.a.on=true;
    Sim e=new Sim(); e.paired[1]=false; Context d=tab(e); Job.read(d); eq(new Memory(d).shown(1),false,"empty channel hidden"); int n=e.moves.size(); eq(Job.switchTo(d,1),"Nothing is paired on channel 2","never sent to an empty channel"); eq(e.moves.size(),n,"not sent");
    Sim x=new Sim(); x.service=false; Job.Report q=Job.read(tab(x)); eq(q.ready,false,"no service"); eq(q.text.contains("no Logitech service; it has: 00001812"),true,"and says what is there");
    Sim y=new Sim(); y.noNames=true; Context f=tab(y); Job.read(f); eq(new Memory(f).name(0),"Device 1","works without names"); eq(new Memory(f).shown(1),true,"offered when unsure");
    Sim z=new Sim(); z.host=0; eq(Job.read(tab(z)).text.startsWith("The mouse isn't on this tablet now"),true,"elsewhere"); Context none=new Context(); eq(Job.read(none).text.startsWith("No Logitech mouse is paired"),true,"none");
    eq(BluetoothGatt.replies,0,"mouse left as it was found"); ears(); More.run(); int before=good+bad; Center.run(); System.out.println("Control Center: "+(good+bad-before)+" checks"); eq(BluetoothGatt.open,0,"every connection closed"); System.out.println(good+" passed, "+bad+" failed"); System.exit(bad); } }
