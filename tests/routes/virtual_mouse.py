"""A made-up MX Master 3S with three channels, for tests only. It never becomes part of an app.

It speaks the mouse's own messages (HID++ 2.0). Each host is the app's real code in a program of its own and
is told only what a real device would notice: that the mouse came, moved or left, and the answers to its own
questions. What the mouse really does is known here alone, and is what the results are compared with."""
import json, subprocess

CHANGE_HOST, HOSTS_INFO, BATTERY, OLD_BATTERY, NAME = 0x1814, 0x1815, 0x1004, 0x1000, 0x0005
TRAVEL, GIVES_UP = 800, 5000            # ms: a device that is awake takes the mouse; nobody did, so it goes back


class Bad(Exception): pass


class Program:
    """A running test program that holds one kind of host."""
    def __init__(self, args, cwd=None, env=None):
        self.p = subprocess.Popen(args, stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True, cwd=cwd, env=env, bufsize=1)
        self.world = None

    def write(self, s): self.p.stdin.write(s + "\n"); self.p.stdin.flush()

    def ask(self, command):
        self.write(command)
        while True:
            l = self.p.stdout.readline()
            if not l: raise Bad("the program ended during: " + command)
            l = l.rstrip("\n")
            if l.startswith("tx "): _, host, frame = l.split(" "); self.write(self.world.heard(host, bytes.fromhex(frame)))
            elif l.startswith("wait "): self.world.now += int(l[5:]); self.write(str(self.world.now))
            elif l.startswith("ok "): return json.loads(l[3:])
            elif l.startswith("bad "): raise Bad(command + ": " + l[4:][:1500])

    def close(self):
        try: self.write("quit")
        except OSError: pass
        self.p.wait(5)


class Host:
    """One device: its channel, whether it can take the mouse, and what its app shows."""
    def __init__(self, world, name, kind, slot, program, how):
        self.world, self.name, self.kind, self.slot, self.program, self.how = world, name, kind, slot, program, how
        self.awake, self.shows = True, {}
        self.do("new", how)

    def do(self, what, *rest):
        self.program.ask("time %d" % self.world.now)
        self.shows = self.program.ask(" ".join([what, self.name] + [str(r) for r in rest]))
        return self.shows


class Mouse:
    def __init__(self, places=None):
        self.on, self.percent, self.state, self.old_battery, self.no_battery, self.no_names = None, 54, 0, False, False, False
        self.paired, self.names = [False] * 3, ["", "", ""]
        self.refuses = self.silent = self.nonsense = False
        self.busy = 0
        self.places = places or {CHANGE_HOST: 10, HOSTS_INFO: 11, BATTERY: 8, OLD_BATTERY: 9, NAME: 3}      # a mouse numbers its features as it likes

    def answer(self, feature, function, data):
        """16 bytes, a number for an error, None for silence, or ("go", channel)."""
        if self.silent: return None
        if self.busy: self.busy -= 1; return 8
        d = bytearray(16)
        what = {v: k for k, v in self.places.items()}.get(feature)
        if feature == 0 and function == 0:
            f = data[0] << 8 | data[1]
            absent = f == HOSTS_INFO and self.no_names or f == BATTERY and (self.old_battery or self.no_battery) or f == OLD_BATTERY and not self.old_battery
            d[0] = 0 if absent else self.places.get(f, 0)
        elif feature == 0 and function == 1: d[0], d[1], d[2] = 4, 5, data[2]         # "are you there?"
        elif what == NAME:
            n = b"MX Master 3S"
            if function == 0: d[0] = len(n)
            elif function == 1: part = n[data[0]:data[0] + 16]; d[:len(part)] = part
            else: d[0] = 3
        elif what == CHANGE_HOST:
            if function == 0: d[0], d[1] = 3, self.on
            else: return 2 if self.refuses else ("go", data[0])
        elif what == HOSTS_INFO:
            if function == 0: d[0], d[2], d[3] = 3, 3, self.on
            else:
                n = self.names[data[0]].encode(); d[0] = data[0]
                if function == 1: d[1], d[4], d[5] = int(self.paired[data[0]]), len(n), 24
                else: d[1] = data[1]; part = n[data[1]:data[1] + 14]; d[2:2 + len(part)] = part
        elif what == BATTERY:
            if function == 0: d[0], d[1] = 15, 3
            else: d[0], d[1], d[2], d[3] = self.percent, 4, self.state, int(self.state != 0)
        elif what == OLD_BATTERY: d[0], d[1], d[2] = self.percent, 50, self.state
        else: return 7
        if self.nonsense: d = bytearray(b"\xee" * 16)
        return bytes(d)


class World:
    def __init__(self, places=None):
        self.now, self.mouse, self.hosts, self.sent, self.heard_from = 60_000, Mouse(places), {}, [], []
        self.programs = []

    def add(self, name, kind, slot, program, how):
        program.world = self
        if program not in self.programs: self.programs.append(program); program.ask("clear")
        h = self.hosts[name] = Host(self, name, kind, slot, program, how)
        self.mouse.paired[slot], self.mouse.names[slot] = True, name
        return h

    def at(self, slot): return next((h for h in self.hosts.values() if h.slot == slot), None)

    # ---- what a host's program asks the mouse ----

    def heard(self, name, f):
        h, m = self.hosts[name], self.mouse
        self.heard_from.append(name)
        windows = h.program.kind == "windows" or h.how in ("mac", "bolt")          # whole 20-byte messages
        if windows: device, feature, function, own, data = f[1], f[2], f[3] >> 4, f[3], f[4:]
        else: feature, function, own, data = f[0], f[1] >> 4, f[1], f[2:]
        data = bytes(data) + bytes(16)
        here = m.on == h.slot and h.awake
        if windows and h.how == "bolt" and (not here or device != 1): return bytes([0x10, device, 0x8F, feature, own, 9, 0]).hex()      # the receiver's own "nobody there"
        if not here: return "fail"
        a = m.answer(feature, function, data)
        if a is None: return "-"
        if isinstance(a, tuple): self.sent.append((name, a[1])); m.on = a[1]; return "gone"
        head = bytes([0x11, device]) if windows else b""
        if isinstance(a, int): return (head + bytes([0xFF, feature, own, a]) + bytes(14)).hex()[:40 if windows else 36]
        return (head + bytes([feature, own]) + a).hex()

    # ---- time, and what everybody can notice ----

    def pass_time(self, ms, ticks=()):
        self.now += ms
        for h in ticks or self.hosts.values(): h.do("tick")

    def lands(self, sender):
        """After a switch: it reaches the other device, or comes back by itself. Returns who has it."""
        sender.do("near", 0)
        target = self.at(self.mouse.on)
        if target is not None and target.awake:
            self.now += TRAVEL
            target.do("near", 1)
            return target
        self.now += GIVES_UP
        self.mouse.on = sender.slot
        if sender.awake: sender.do("near", 1)
        return sender

    def put(self, slot):
        """The person turns the mouse over and presses its button."""
        old, new = self.at(self.mouse.on), self.at(slot)
        if old is new: return
        if old is not None: old.do("near", 0)
        self.mouse.on = slot
        self.now += TRAVEL
        if new is not None: new.do("near", 1)
