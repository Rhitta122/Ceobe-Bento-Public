// SPDX-License-Identifier: AGPL-3.0-only
namespace Tide;

public sealed partial class Shell
{
    // Inline, so the same controls can be used in the non-activating HUD.
    // Each view owns one pad. Values are never written through to a run.
    sealed class TallyPad
    {
        string active="",buffer="";
        readonly string id;
        readonly Shell ui;
        internal Action Repaint{get;set;}=()=>{};
        internal TallyPad(Shell ui,string id)
        {
            this.ui=ui;this.id=id;
        }
        internal void Close(){active=buffer="";}
        internal UIElement Fields(params (string Name,int? Read,int Digits,string Placeholder,Action<int?> Save)[] items)
        {
            var fields=new WrapPanel();
            int pos=Array.FindIndex(items,x=>x.Name==active);
            if(pos<0)Close();
            foreach(var cell in items){
                bool on=active==cell.Name;
                string number=cell.Read?.ToString()??cell.Placeholder;
                var tap=ui.LunchButton(number,()=>{
                    string chosen=active;Close();
                    if(chosen!=cell.Name)active=cell.Name;
                    Repaint();
                },on,id+cell.Name);
                tap.MinWidth=78;
                tap.ToolTip="点选数字替换"+cell.Name+"，清空可撤回本次输入";
                fields.Children.Add(V(T(cell.Name,12,ui.Skin.Second,false,M(0,3,10,4)),tap));
            }
            if(pos<0)return fields;
            var target=items[pos];
            var keys=new WrapPanel();
            void Key(string text,Action action,bool on=false){
                var btn=ui.LunchButton(text,()=>{action();Repaint();},on,id+"键 "+text);
                btn.MinWidth=35;btn.Padding=M(6,0);keys.Children.Add(btn);
            }
            for(int i=1;i<=10;i++){
                string digit=(i%10).ToString();
                Key(digit,()=>{
                    if(buffer.Length>=target.Digits)return;
                    buffer=(buffer=="0"?"":buffer)+digit;
                    target.Save(int.Parse(buffer));
                });
            }
            Key("退格",()=>{
                string digits=buffer.Length>0?buffer:target.Read?.ToString()??"";
                buffer=digits.Length<2?"":digits[..^1];
                target.Save(buffer.Length==0?null:int.Parse(buffer));
            });
            Key("清空",()=>{buffer="";target.Save(null);});
            Key("完成",Close,true);
            return V(fields,T(target.Name+"   ·   "+(buffer==""?"重填":"正在输入  "+buffer),12,ui.Skin.Second,false,M(0,3,0,5)),keys);
        }
    }
}
