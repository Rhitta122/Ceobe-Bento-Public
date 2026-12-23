namespace Tide;

internal sealed partial class GameShortcut {
    // The app's own HWND receives WM_INPUT only for the lifetime of WatchGame.
    // INPUTSINK leaves normal keyboard delivery to the game intact.
    const uint InputSink=0x100,Remove=1,ReadPacket=0x10000003;
    const int WmInput=0xff;
    [StructLayout(LayoutKind.Sequential)]
    struct Device { public ushort Page,Usage;public uint Flags;public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)]
    struct Header { public uint Type,Size;public IntPtr Device,Param; }
    // Leave room for the full RAWINPUT union even for a padded keyboard record.
    [StructLayout(LayoutKind.Sequential,Size=48)]
    struct KeyboardPacket {
        public Header Header;
        public ushort Scan,Flags,Reserved,Key;
        public uint Message,Extra;
    }
    [DllImport("user32.dll")]
    static extern bool RegisterRawInputDevices(ref Device device,uint count,uint size);
    [DllImport("user32.dll")]
    static extern uint GetRegisteredRawInputDevices([Out] Device[]? devices,ref uint count,uint size);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr handle,uint command,out KeyboardPacket input,ref uint bytes,uint headerSize);
    static readonly uint DeviceSize=(uint)Marshal.SizeOf<Device>();
    static readonly uint HeaderSize=(uint)Marshal.SizeOf<Header>();
    static readonly uint PacketSize=(uint)Marshal.SizeOf<KeyboardPacket>();
    HwndSource? receiver;
    IntPtr registeredWindow;
    int modifiers;
    internal bool TabAttached=>receiver!=null;

    // Windows allows a single keyboard target per process. Do not displace one
    // already owned by another component or remove it on our way out.
    internal static IntPtr? KeyboardOwner(){
        uint count=0;
        if(GetRegisteredRawInputDevices(null,ref count,DeviceSize)!=0)return null;
        if(count==0)return IntPtr.Zero;
        var devices=new Device[count];
        if(GetRegisteredRawInputDevices(devices,ref count,DeviceSize)==uint.MaxValue)return null;
        foreach(var d in devices)if(d.Page==1&&d.Usage==6)return d.Target==IntPtr.Zero?null:d.Target;
        return IntPtr.Zero;
    }
    bool AttachTab(HwndSource window){
        if(window.IsDisposed||window.Handle==IntPtr.Zero||KeyboardOwner()!=IntPtr.Zero)return false;
        var d=new Device{Page=1,Usage=6,Flags=InputSink,Target=window.Handle};
        window.AddHook(OnInput);
        if(!RegisterRawInputDevices(ref d,1,DeviceSize)){window.RemoveHook(OnInput);return false;}
        receiver=window;registeredWindow=d.Target;
        return true;
    }
    void DetachTab(){
        if(receiver==null)return;
        if(!receiver.IsDisposed)receiver.RemoveHook(OnInput);
        if(KeyboardOwner()==registeredWindow){
            var d=new Device{Page=1,Usage=6,Flags=Remove};
            RegisterRawInputDevices(ref d,1,DeviceSize);
        }
        receiver=null;registeredWindow=IntPtr.Zero;
    }
    IntPtr OnInput(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
        if(message!=WmInput||stopped)return IntPtr.Zero;
        if(!active()){held=false;modifiers=0;return IntPtr.Zero;}
        uint bytes=PacketSize;
        uint read=GetRawInputData(lp,ReadPacket,out var input,ref bytes,HeaderSize);
        if(read>=HeaderSize+16&&read<=PacketSize&&input.Header.Type==1)
            TabEvent(input.Key,input.Scan,input.Flags);
        // Do not mark WM_INPUT handled. Let the window's default procedure clean up.
        return IntPtr.Zero;
    }
    internal void TabEvent(int vk,int scan,int flags){
        if(stopped||!active())return;
        bool pressed=(flags&1)==0,extended=(flags&2)!=0;
        if(vk==9){Edge(pressed);return;}
        // Keep just the modifier bits, including both sides of the keyboard.
        int bit=vk switch{
            0x10=>scan==0x36?2:1,0xA0=>1,0xA1=>2,
            0x11=>extended?8:4,0xA2=>4,0xA3=>8,
            0x12=>extended?32:16,0xA4=>16,0xA5=>32,
            0x5B=>64,0x5C=>128,_=>0
        };
        if(bit!=0)modifiers=pressed?modifiers|bit:modifiers&~bit;
    }
}
