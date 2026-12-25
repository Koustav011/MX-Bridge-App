package android.content.res;
/** Finds names in the real, generated R class. */
public class Resources { public int getIdentifier(String n,String kind,String p){ if(!p.equals("mouseswitcher.tablet")) throw new RuntimeException("package "+p); try{ return Class.forName("mouseswitcher.tablet.R$"+kind).getField(n).getInt(null);}catch(ReflectiveOperationException e){ throw new RuntimeException("no "+kind+" "+n); } }
 public Configuration getConfiguration(){return new Configuration();} public android.util.DisplayMetrics getDisplayMetrics(){return new android.util.DisplayMetrics();}
 public static String name(String kind,int v){ if(v==0x01020000) return "background"; try{ for(java.lang.reflect.Field f:Class.forName("mouseswitcher.tablet.R$"+kind).getFields()) if(f.getInt(null)==v) return f.getName(); }catch(ReflectiveOperationException e){} throw new RuntimeException("no "+kind+" "+v); } }
