using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace BusPuzzle3D.Editor {
[Serializable] public class CarColumnDraft { public List<CarData> cars=new List<CarData>(); }
public partial class HumanMapPainterWindow {
 [SerializeField] List<CarColumnDraft> carColumns=new List<CarColumnDraft>();
 [SerializeField] int selectedCarColor=-1,waitSlotCount=3,editorTab;
 [SerializeField] Texture2D sourceImage;
 [SerializeField] bool keepAspect=true;
 [SerializeField] float alphaThreshold=.1f;
 Vector2 carScroll,balanceScroll;
 GlobalColorConfig Palette=>GlobalColorConfig.Instance;
 Dictionary<int,int> HumanCounts(){var d=new Dictionary<int,int>();foreach(int id in colors){if(id<0)continue;d.TryGetValue(id,out int n);d[id]=n+1;}return d;}
 Dictionary<int,int> SeatCounts(){var d=new Dictionary<int,int>();foreach(var line in carColumns)foreach(var car in line.cars){d.TryGetValue(car.color,out int n);d[car.color]=n+car.quantity;}return d;}
 CarLineData[] ExportCars(){var result=new CarLineData[carColumns.Count];for(int i=0;i<result.Length;i++){var list=new List<CarData>();foreach(var c in carColumns[i].cars)list.Add(new CarData{color=c.color,quantity=c.quantity});result[i]=new CarLineData{cars=list.ToArray()};}return result;}
 void LoadCars(){carColumns.Clear();if(levelData.lines!=null)foreach(var line in levelData.lines){var draft=new CarColumnDraft();if(line?.cars!=null)foreach(var c in line.cars)if(c!=null)draft.cars.Add(new CarData{color=c.color,quantity=c.quantity});carColumns.Add(draft);}waitSlotCount=Mathf.Max(1,levelData.maxSlot);}
 void DrawSwatch(Rect rect,int id,string label,bool selected){if(Event.current.type!=EventType.Repaint)return;var c=Palette.TryGet(id,out var e)?e.displayColor:Color.magenta;c.a=1;EditorGUI.DrawRect(rect,selected?Color.cyan:Color.gray);var inner=new Rect(rect.x+2,rect.y+2,rect.width-4,rect.height-4);EditorGUI.DrawRect(inner,c);var style=new GUIStyle(EditorStyles.boldLabel){alignment=TextAnchor.MiddleCenter};style.normal.textColor=c.grayscale>.55?Color.black:Color.white;GUI.Label(inner,label,style);}
 void DrawCarEditor(){
  var humans=HumanCounts();var seats=SeatCounts();var ids=new List<int>(humans.Keys);ids.Sort();if(!humans.ContainsKey(selectedCarColor))selectedCarColor=ids.Count>0?ids[0]:-1;
  EditorGUILayout.HelpBox("Chọn màu, thêm cột rồi đặt xe. Hàng 1 là đầu hàng. Mũi tên ngang chuyển xe sang cuối cột bên cạnh; mũi tên dọc chỉnh thứ tự.",MessageType.Info);
  waitSlotCount=Mathf.Clamp(EditorGUILayout.IntField("Số ô hàng chờ",waitSlotCount),1,64);
  int col=0,perRow=Mathf.Max(1,(int)((position.width-20)/85));EditorGUILayout.BeginHorizontal();
  foreach(int id in ids){if(col>0&&col%perRow==0){EditorGUILayout.EndHorizontal();EditorGUILayout.BeginHorizontal();}col++;Rect r=GUILayoutUtility.GetRect(80,38,GUILayout.Width(80));if(GUI.Button(r,""))selectedCarColor=id;DrawSwatch(r,id,$"ID {id} / {humans[id]}",selectedCarColor==id);}EditorGUILayout.EndHorizontal();
  balanceScroll=EditorGUILayout.BeginScrollView(balanceScroll,GUILayout.Height(90));var all=new SortedSet<int>(humans.Keys);all.UnionWith(seats.Keys);foreach(int id in all){humans.TryGetValue(id,out int h);seats.TryGetValue(id,out int s);EditorGUILayout.LabelField($"ID {id}: {h} người / {s} ghế — "+(h==s?"ĐỦ":s<h?$"thiếu {h-s}":$"thừa {s-h}"));}EditorGUILayout.EndScrollView();
  bool valid=CarLayoutValidation.Validate(colors,ExportCars(),out string error);EditorGUILayout.HelpBox(valid?"Đủ ghế theo từng màu. Có thể lưu.":error,valid?MessageType.Info:MessageType.Warning);
  if(GUILayout.Button("+ Thêm cột"))carColumns.Add(new CarColumnDraft());Action action=null;
  carScroll=EditorGUILayout.BeginScrollView(carScroll);EditorGUILayout.BeginHorizontal();
  for(int i=0;i<carColumns.Count;i++){int ci=i;var line=carColumns[i];EditorGUILayout.BeginVertical(EditorStyles.helpBox,GUILayout.Width(180));EditorGUILayout.LabelField("CỘT "+(i+1),EditorStyles.boldLabel);
   using(new EditorGUI.DisabledScope(line.cars.Count>0)){if(GUILayout.Button("Xóa cột trống"))action=()=>carColumns.RemoveAt(ci);}
   for(int j=0;j<line.cars.Count;j++){int row=j;var car=line.cars[j];EditorGUILayout.BeginVertical(EditorStyles.helpBox);Rect r=GUILayoutUtility.GetRect(165,32);DrawSwatch(r,car.color,$"Hàng {j+1} · ID {car.color}",false);
    EditorGUILayout.BeginHorizontal();GUILayout.Label("Ghế",GUILayout.Width(35));car.quantity=Mathf.Clamp(EditorGUILayout.IntField(car.quantity),1,4096);EditorGUILayout.EndHorizontal();
    using(new EditorGUI.DisabledScope(selectedCarColor<0)){if(GUILayout.Button("Đổi sang màu chọn"))car.color=selectedCarColor;}
    EditorGUILayout.BeginHorizontal();using(new EditorGUI.DisabledScope(j==0)){if(GUILayout.Button("↑"))action=()=>{line.cars.RemoveAt(row);line.cars.Insert(row-1,car);};}using(new EditorGUI.DisabledScope(j==line.cars.Count-1)){if(GUILayout.Button("↓"))action=()=>{line.cars.RemoveAt(row);line.cars.Insert(row+1,car);};}
    using(new EditorGUI.DisabledScope(i==0)){if(GUILayout.Button("←"))action=()=>{line.cars.RemoveAt(row);carColumns[ci-1].cars.Add(car);};}using(new EditorGUI.DisabledScope(i==carColumns.Count-1)){if(GUILayout.Button("→"))action=()=>{line.cars.RemoveAt(row);carColumns[ci+1].cars.Add(car);};}EditorGUILayout.EndHorizontal();
    if(GUILayout.Button("Xóa xe"))action=()=>line.cars.RemoveAt(row);EditorGUILayout.EndVertical();}
   using(new EditorGUI.DisabledScope(selectedCarColor<0)){if(GUILayout.Button("+ Đặt xe")){int id=selectedCarColor;humans.TryGetValue(id,out int h);seats.TryGetValue(id,out int s);action=()=>line.cars.Add(new CarData{color=id,quantity=Mathf.Max(1,h-s)});}}
   EditorGUILayout.EndVertical();}
  EditorGUILayout.EndHorizontal();EditorGUILayout.EndScrollView();if(action!=null){action();Repaint();}
 }
 void DrawImageImport(){sourceImage=(Texture2D)EditorGUILayout.ObjectField("Ảnh nguồn",sourceImage,typeof(Texture2D),false);
  keepAspect=EditorGUILayout.Toggle("Giữ tỷ lệ ảnh",keepAspect);alphaThreshold=EditorGUILayout.Slider("Ngưỡng trong suốt",alphaThreshold,0,1);
  using(new EditorGUI.DisabledScope(sourceImage==null)){if(GUILayout.Button("Chuyển ảnh thành map")&&EditorUtility.DisplayDialog("Chuyển ảnh","Thay bản vẽ hiện tại? Xe vẫn giữ nguyên để bạn chỉnh số ghế.","Chuyển","Hủy")){try{colors=ImagePaletteConverter.Convert(sourceImage,size,keepAspect,alphaThreshold,Palette);RebuildPreview();}catch(Exception ex){EditorUtility.DisplayDialog("Nhập ảnh",ex.Message,"OK");}}}
 }
}
public static class CarLayoutValidation {
 public static bool Validate(int[] colors,CarLineData[] lines,out string error){var humans=new Dictionary<int,int>();var seats=new Dictionary<int,long>();if(colors!=null)foreach(int c in colors){if(c<0)continue;humans.TryGetValue(c,out int n);humans[c]=n+1;}if(humans.Count==0){error="Map chưa có người.";return false;}
 int total=0;if(lines!=null)foreach(var line in lines){if(line?.cars==null)continue;foreach(var car in line.cars){if(car==null||car.quantity<1){error="Số ghế mỗi xe phải lớn hơn 0.";return false;}if(!humans.ContainsKey(car.color)){error="Xe màu "+car.color+" không có người tương ứng.";return false;}seats.TryGetValue(car.color,out long n);seats[car.color]=n+car.quantity;total++;}}
 if(total==0){error="Chưa đặt xe. Thêm cột rồi đặt xe.";return false;}foreach(var pair in humans){seats.TryGetValue(pair.Key,out long n);if(n!=pair.Value){error=$"ID {pair.Key}: {pair.Value} người, {n} ghế. Cần bằng nhau theo từng màu.";return false;}}error=null;return true;
 }
}
}
