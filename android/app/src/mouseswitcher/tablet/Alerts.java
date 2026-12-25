package mouseswitcher.tablet;

/** One warning for each step down, one "full" for each charge. No repeats. Pure Java, covered by the tests. */
final class Alerts {
    static final int NONE = 0, LOW = 1, CRITICAL = 2, FULL = 3;

    int told;                   // 0, 20, 10, or 100 for "full"
    boolean wasCharging;

    Alerts(int told, boolean wasCharging) { this.told = told; this.wasCharging = wasCharging; }

    int next(int percent, int state) {
        if (percent < 0) return NONE;
        if (state == Mouse.Power.CHARGING) { wasCharging = true; told = 0; return NONE; }
        if (state == Mouse.Power.FULL) {
            boolean news = wasCharging && told != 100;
            wasCharging = false;
            told = 100;
            return news ? FULL : NONE;
        }
        if (state == Mouse.Power.PROBLEM) return NONE;
        wasCharging = false;
        if (told == 100 || percent >= 25) told = 0;
        if (percent <= 10 && told != 10) { told = 10; return CRITICAL; }
        if (percent <= 20 && told == 0) { told = 20; return LOW; }
        return NONE;
    }
}
