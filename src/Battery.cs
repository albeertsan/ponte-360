using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Ponte
{
    // Consulta as propriedades PnP que o Windows já conhece, sem abrir uma
    // conexão GATT, escrever no HID ou consultar a bateria do computador.
    internal static class BatteryReader
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Key
        {
            public Guid Format;
            public uint Id;
            public Key(string guid,uint id){ Format=new Guid(guid); Id=id; }
        }
        [StructLayout(LayoutKind.Sequential)]
        struct DeviceInfo
        {
            public uint Size;
            public Guid Class;
            public uint Node;
            public IntPtr Reserved;
        }
        static readonly Key InstanceId=new Key("78C34FC8-104A-4ACA-9EA4-524D52996E57",256);
        static readonly Key ContainerId=new Key("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C",2);
        static readonly Key BatteryLevel=new Key("104EA319-6EE2-4701-BD47-8DDBF425BBE5",2);
        static readonly Guid SystemContainer=new Guid("00000000-0000-0000-ffff-ffffffffffff");
        const uint ByteType=3,GuidType=13,StringType=18,Missing=0x25;

        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern uint CM_Get_Device_Interface_PropertyW(string path,ref Key key,out uint type,
            [Out] byte[] data,ref uint size,uint flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
        [DllImport("cfgmgr32.dll",ExactSpelling=true)]
        static extern uint CM_Get_DevNode_PropertyW(uint node,ref Key key,out uint type,
            [Out] byte[] data,ref uint size,uint flags);
        [DllImport("setupapi.dll",ExactSpelling=true)]
        static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid,IntPtr enumerator,IntPtr owner,uint flags);
        [DllImport("setupapi.dll",ExactSpelling=true,SetLastError=true)]
        static extern bool SetupDiEnumDeviceInfo(IntPtr set,uint index,ref DeviceInfo device);
        [DllImport("setupapi.dll",ExactSpelling=true)]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        internal static int? Parse(uint type,byte[] data,uint size)
        {
            if(type!=ByteType || data==null || data.Length<1 || size!=1 || data[0]>100)return null;
            return data[0];
        }
        internal static bool Physical(Guid id)
        {
            return id!=Guid.Empty && id!=SystemContainer;
        }
        static uint? Resolve(string path)
        {
            if(String.IsNullOrEmpty(path) || path.IndexOf('\0')>=0 ||
                !path.StartsWith(@"\\?\HID#",StringComparison.OrdinalIgnoreCase))return null;
            foreach(string tag in new[]{"IG_","VIGEM","VID_045E&PID_028E","VID_045E&PID_02D1",
                "VID_045E&PID_02FF","VID_28DE&PID_11FF"})
                if(path.IndexOf(tag,StringComparison.OrdinalIgnoreCase)>=0)return null;
            // O nome da interface é opaco. Pedir o ID ao gerenciador PnP evita
            // inferir um dispositivo por nome, VID/PID ou endereço Bluetooth.
            var data=new byte[512];
            uint size=(uint)data.Length,type,node;
            Key key=InstanceId;
            if(CM_Get_Device_Interface_PropertyW(path,ref key,out type,data,ref size,0)!=0 ||
                type!=StringType || size<4 || size>data.Length || (size&1)!=0 ||
                data[size-1]!=0 || data[size-2]!=0)return null;
            string id=Encoding.Unicode.GetString(data,0,(int)size-2);
            if(id.IndexOf('\0')>=0 || CM_Locate_DevNodeW(out node,id,0)!=0)return null;
            return node;
        }
        static Guid Container(uint node)
        {
            var data=new byte[16];
            uint size=16,type;
            Key key=ContainerId;
            if(CM_Get_DevNode_PropertyW(node,ref key,out type,data,ref size,0)==0 &&
                type==GuidType && size==16)return new Guid(data);
            return Guid.Empty;
        }

        internal static int? Read(string hidInterfacePath)
        {
            Guid container; int matched;
            return Probe(hidInterfacePath,out container,out matched);
        }
        internal static int? Probe(string path,out Guid container,out int matched)
        {
            container=Guid.Empty;
            matched=0;
            uint? source=Resolve(path);
            if(!source.HasValue)return null;
            container=Container(source.Value);
            if(!Physical(container))return null;

            // Inclui o próprio nó, ancestrais e serviços irmãos do BLE de
            // qualquer classe. Só ler o nível quando o contêiner é idêntico.
            const uint present=2,allClasses=4;
            IntPtr set=SetupDiGetClassDevsW(IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,present|allClasses);
            if(set==new IntPtr(-1) || set==IntPtr.Zero)return null;
            try
            {
                bool found=false;
                int count=0;
                int? level=null;
                var info=new DeviceInfo{Size=(uint)Marshal.SizeOf(typeof(DeviceInfo))};
                for(uint i=0;;i++)
                {
                    if(!SetupDiEnumDeviceInfo(set,i,ref info))
                    {
                        if(Marshal.GetLastWin32Error()!=259)return null; // ERROR_NO_MORE_ITEMS
                        break;
                    }
                    if(Container(info.Node)!=container)continue;
                    count++;
                    if(info.Node==source.Value)found=true;
                    Key key=BatteryLevel;
                    uint size=1,type;
                    var data=new byte[1];
                    uint result=CM_Get_DevNode_PropertyW(info.Node,ref key,out type,data,ref size,0);
                    if(result==Missing)continue;
                    if(result!=0)return null;
                    int? value=Parse(type,data,size);
                    if(!value.HasValue || (level.HasValue && level!=value))return null;
                    level=value;
                }
                // Ignorar valores conflitantes e desconexões durante a leitura.
                if(!found || Resolve(path)!=source || Container(source.Value)!=container)return null;
                matched=count;
                return level;
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }
    }
}
