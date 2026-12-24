using System;
using System.Linq;
using Microsoft.Win32;

namespace Glacier {
  internal static class Transparency {
    const string Location=@"HKEY_CURRENT_USER\Software\GlacierDesktop";
    const string Key="MaterialV2";
    // Only slots 0 and 1 are percentages. 4..7 are switches.
    // Native backgrounds are 0=original, 1=Mica, 2=Desktop Acrylic.
    public static readonly int[] Defaults={60,24,2,2,1,1,1,1,2,2,2,2,2,2,2};
    public static readonly int[] Maximum={95,65,2,2,1,1,1,1,2,2,2,2,2,2,2};
    public static readonly int[] DesktopSlots={0,1,13},SystemSlots={2,14,8,9,10,12,3,11};
    public static readonly int[] Values=Read();
    static int[] Read(){
      try{
        byte[] stored=Registry.GetValue(Location,Key,null) as byte[];
        if(stored!=null&&stored.Length==Defaults.Length)return Decode(stored,false);
        stored=Registry.GetValue(Location,"TransparencyV1",null) as byte[];
        if(stored!=null&&(stored.Length==4||stored.Length==5||stored.Length==8||stored.Length==Defaults.Length))
          return Decode(stored,true);
      }catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex.Message);}
      return (int[])Defaults.Clone();
    }
    internal static int[] Decode(byte[] stored,bool legacy){
      var values=Defaults.Select((n,i)=>i<stored.Length?Math.Min(Maximum[i],(int)stored[i]):n).ToArray();
      if(!legacy)return values;
      // Preserve explicit opt-outs and avoid interpreting a small old alpha
      // percentage as a specific Windows material.
      foreach(int index in SystemSlots.Concat(new[]{13}))
        if(index<stored.Length)values[index]=stored[index]==0?0:Defaults[index];
      if(stored.Length<=8){
        values[14]=values[2];
        foreach(int index in new[]{8,9,10,11,12})values[index]=values[3];
      }
      return values;
    }
    public static void Save(int[] settings){
      if(settings==null||settings.Length!=Defaults.Length||settings.Where((n,i)=>n<0||n>Maximum[i]).Any())
        throw new ArgumentException("设置值超出可用范围。");
      Registry.SetValue(Location,Key,settings.Select(v=>(byte)v).ToArray(),RegistryValueKind.Binary);
      settings.CopyTo(Values,0);
    }
  }
}
