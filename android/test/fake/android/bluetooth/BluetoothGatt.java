package android.bluetooth;
import java.util.*; import java.util.concurrent.*; public class BluetoothGatt { static final ScheduledExecutorService ex=Executors.newScheduledThreadPool(1,new ThreadFactory(){public Thread newThread(Runnable r){Thread t=new Thread(r);t.setDaemon(true);return t;}});
 public static int open; static int tries; final BluetoothDevice.Radio r; final BluetoothGattCallback cb; volatile boolean closed; final BluetoothGattService s=new BluetoothGattService(), hid=new BluetoothGattService(), bat=new BluetoothGattService();
 BluetoothGatt(BluetoothDevice.Radio radio,BluetoothGattCallback c){ r=radio;cb=c;open++; s.u=UUID.fromString("00010000-0000-1000-8000-011f2000046d");s.c=new BluetoothGattCharacteristic();bat.u=UUID.fromString("0000180f-0000-1000-8000-00805f9b34fb");bat.c=new BluetoothGattCharacteristic();hid.u=UUID.fromString("00001812-0000-1000-8000-00805f9b34fb");
  if(!r.near()) { waitFor(System.nanoTime()); } else { if(r.failFirst()>tries++) later(new Runnable(){public void run(){cb.onConnectionStateChange(BluetoothGatt.this,133,0);}}); else {tries=0; later(new Runnable(){public void run(){cb.onConnectionStateChange(BluetoothGatt.this,0,2);watch();}});} } }
 public static int giveUpMs=30000; volatile boolean linked;
 void waitFor(final long t){ later(new Runnable(){public void run(){ if(r.near()){linked=true;cb.onConnectionStateChange(BluetoothGatt.this,0,2);watch();} else if((System.nanoTime()-t)/1000000>giveUpMs) cb.onConnectionStateChange(BluetoothGatt.this,133,0); else waitFor(t);}}); }
 void watch(){ later(new Runnable(){public void run(){ if(!r.near()){ if(!r.lateDrop()&&!told) {told=true;cb.onConnectionStateChange(BluetoothGatt.this,19,0);} } else watch(); }}); }
 boolean told; public static byte replies;
 void later(final Runnable x){ex.schedule(new Runnable(){public void run(){if(!closed)x.run();}},stepMs,TimeUnit.MILLISECONDS);} public static int stepMs=15;
 public boolean discoverServices(){later(new Runnable(){public void run(){cb.onServicesDiscovered(BluetoothGatt.this,0);}});return true;}
 public BluetoothGattService getService(UUID u){return u.equals(bat.u)?(r.plain()<0?null:bat):r.hasService()&&u.equals(s.u)?s:null;} public List<BluetoothGattService> getServices(){return Arrays.asList(hid);}
 public boolean readCharacteristic(final BluetoothGattCharacteristic c){c.setValue(new byte[]{(byte)r.plain()});later(new Runnable(){public void run(){cb.onCharacteristicRead(BluetoothGatt.this,c,0);}});return true;}
 public boolean setCharacteristicNotification(BluetoothGattCharacteristic c,boolean b){return true;}
 public boolean writeDescriptor(BluetoothGattDescriptor d){replies=d.v[0];later(new Runnable(){public void run(){cb.onDescriptorWrite(BluetoothGatt.this,null,0);}});return true;}
 public boolean writeCharacteristic(final BluetoothGattCharacteristic c){ if(r.blocked()) throw new SecurityException("Need BLUETOOTH_PRIVILEGED"); final byte[] m=c.getValue().clone(); later(new Runnable(){public void run(){ byte[] a=r.message(m); if(!r.near()){ if(r.lateDrop()) return; cb.onCharacteristicWrite(BluetoothGatt.this,c,0); return; }
   cb.onCharacteristicWrite(BluetoothGatt.this,c,0); note(new byte[]{4,0,1,1,1,0,0,0,0,0,0,0,0,0,0,0,0,0}); if(a!=null) note(a); } }); return true; }
 void note(byte[] a){if(replies==0)return;BluetoothGattCharacteristic n=new BluetoothGattCharacteristic();n.setValue(a);cb.onCharacteristicChanged(this,n);}
 public void close(){closed=true;open--;} }