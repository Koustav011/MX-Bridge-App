package android.widget;
import java.util.*; import android.content.res.Resources;
/** Writes down what the widget asks for, so a test or the preview can look at it. */
public class RemoteViews { public final String layout; public final Map<String,Map<String,Object>> set=new TreeMap<String,Map<String,Object>>(); public RemoteViews land,port;
 public RemoteViews(String p,int l){layout=Resources.name("layout",l);} public RemoteViews(RemoteViews a,RemoteViews b){layout="both";land=a;port=b;}
 private void put(int id,String k,Object v){String n=Resources.name("id",id);if(!set.containsKey(n))set.put(n,new TreeMap<String,Object>());set.get(n).put(k,v);}
 public void setTextViewText(int id,CharSequence s){put(id,"text",s.toString());} public void setViewVisibility(int id,int v){put(id,"visible",v);} public void setInt(int id,String m,int v){put(id,m,v);} public void setImageViewResource(int id,int r){put(id,"image",Resources.name("drawable",r));}
 public void setContentDescription(int id,CharSequence s){put(id,"says",s.toString());} public void setOnClickPendingIntent(int id,android.app.PendingIntent p){put(id,"tap",p.what);} 
 public void setViewPadding(int id,int l,int t,int r,int b){put(id,"top",t);put(id,"bottom",b);}
 public Object get(String id,String k){return set.containsKey(id)?set.get(id).get(k):null;}
 public String json(){StringBuilder b=new StringBuilder("{\"layout\":\""+layout+"\",\"set\":{");String c="";for(Map.Entry<String,Map<String,Object>> e:set.entrySet()){b.append(c).append('"').append(e.getKey()).append("\":{");c=",";String d="";for(Map.Entry<String,Object> f:e.getValue().entrySet()){b.append(d).append('"').append(f.getKey()).append("\":");d=",";Object v=f.getValue();b.append(v instanceof Integer?v.toString():"\""+v.toString().replace("\"","\\\"")+"\"");}b.append('}');}return b.append("}}").toString();} }
