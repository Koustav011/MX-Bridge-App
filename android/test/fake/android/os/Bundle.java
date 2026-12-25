package android.os;
public class Bundle { public java.util.Map<String,Integer> m=new java.util.HashMap<String,Integer>(); public int getInt(String k){return m.containsKey(k)?m.get(k):0;} }
