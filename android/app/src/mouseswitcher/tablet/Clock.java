package mouseswitcher.tablet;

/** The time. The tests put their own clock here, so that nine seconds or fourteen days take no time. */
class Clock {
    static volatile Clock source = new Clock();
    long millis() { return System.currentTimeMillis(); }
    /** False: use an ordinary timer. */
    boolean later(Runnable what, long ms) { return false; }
    static long now() { return source.millis(); }
}
