using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace BusPuzzle3D.Editor {

public partial class HumanMapPainterWindow {
 [SerializeField] List<CarColumnDraft> carColumns=new List<CarColumnDraft>();
 [SerializeField] int selectedCarColor=-1,waitSlotCount=5,editorTab;
 [SerializeField] Texture2D sourceImage;
 [SerializeField] bool keepAspect=true;
 [SerializeField] float alphaThreshold=.1f;
 Vector2 carScroll,balanceScroll;
 GlobalColorConfig Palette=>GlobalColorConfig.Instance;
 Dictionary<int,int> HumanCounts(){var d=new Dictionary<int,int>();foreach(int id in colors){if(id<0)continue;d.TryGetValue(id,out int n);d[id]=n+1;}return d;}
 Dictionary<int,int> SeatCounts(){var d=new Dictionary<int,int>();foreach(var line in carColumns)foreach(var car in line.cars){d.TryGetValue(car.color,out int n);d[car.color]=n+car.quantity;}return d;}
 CarLineData[] ExportCars(){var result=new CarLineData[carColumns.Count];for(int i=0;i<result.Length;i++){var list=new List<CarData>();foreach(var c in carColumns[i].cars)list.Add(c.Copy());result[i]=new CarLineData{cars=list.ToArray()};}return result;}
 void LoadCars(){pendingLinkCar=null;carColumns.Clear();if(levelData.lines!=null)foreach(var line in levelData.lines){var draft=new CarColumnDraft();if(line?.cars!=null)foreach(var c in line.cars)if(c!=null)draft.cars.Add(c.Copy());carColumns.Add(draft);}waitSlotCount=Mathf.Max(1,levelData.maxSlot);}
 void DrawSwatch(Rect rect,int id,string label,bool selected,bool hidden=false){if(Event.current.type!=EventType.Repaint)return;var c=Palette.TryGet(id,out var e)?e.displayColor:Color.magenta;if(hidden)c=Color.gray;c.a=1;EditorGUI.DrawRect(rect,selected?Color.cyan:Color.gray);var inner=new Rect(rect.x+2,rect.y+2,rect.width-4,rect.height-4);EditorGUI.DrawRect(inner,c);var style=new GUIStyle(EditorStyles.boldLabel){alignment=TextAnchor.MiddleCenter};style.normal.textColor=c.grayscale>.55?Color.black:Color.white;GUI.Label(inner,label,style);}
 void DrawCarEditor(){
  var humans=HumanCounts();var seats=SeatCounts();var ids=new List<int>(humans.Keys);ids.Sort();if(!humans.ContainsKey(selectedCarColor))selectedCarColor=ids.Count>0?ids[0]:-1;
  EditorGUILayout.HelpBox("Chọn màu, thêm cột rồi đặt xe. Hàng 1 là đầu hàng. Mũi tên ngang chuyển xe sang cuối cột bên cạnh; mũi tên dọc chỉnh thứ tự.",MessageType.Info);
  int newSlots=Mathf.Clamp(EditorGUILayout.IntField("Số ô hàng chờ",waitSlotCount),1,64);if(newSlots!=waitSlotCount){RecordToolUndo("Change slot count");waitSlotCount=newSlots;}
  int col=0,perRow=Mathf.Max(1,(int)((position.width-20)/85));EditorGUILayout.BeginHorizontal();
  foreach(int id in ids){if(col>0&&col%perRow==0){EditorGUILayout.EndHorizontal();EditorGUILayout.BeginHorizontal();}col++;Rect r=GUILayoutUtility.GetRect(80,38,GUILayout.Width(80));if(GUI.Button(r,""))selectedCarColor=id;DrawSwatch(r,id,$"ID {id} / {humans[id]}",selectedCarColor==id);}EditorGUILayout.EndHorizontal();
  bool valid=CarLayoutValidation.Validate(colors,ExportCars(),out string error)&&CarLinkRules.Validate(ExportCars(),waitSlotCount,out error)&&LevelKeyRules.Validate(size,colors,mapKeys,ExportCars(),out error);EditorGUILayout.HelpBox(valid?"Đủ ghế theo từng màu. Có thể lưu.":error,valid?MessageType.Info:MessageType.Warning);
  if(GUILayout.Button("+ Thêm cột")){RecordToolUndo("Add car column");carColumns.Add(new CarColumnDraft());}Action action=null;
  carScroll=EditorGUILayout.BeginScrollView(carScroll);BeginCarConnections();EditorGUILayout.BeginHorizontal();
  for(int i=0;i<carColumns.Count;i++){int ci=i;var line=carColumns[i];if(i>0)GUILayout.Space(28);EditorGUILayout.BeginVertical(EditorStyles.helpBox,GUILayout.Width(180));EditorGUILayout.LabelField("CỘT "+(i+1),EditorStyles.boldLabel);
   using(new EditorGUI.DisabledScope(line.cars.Count>0)){if(GUILayout.Button("Xóa cột trống"))action=()=>carColumns.RemoveAt(ci);}
   for(int j=0;j<line.cars.Count;j++){int row=j;var car=line.cars[j];EditorGUILayout.BeginVertical(EditorStyles.helpBox);Rect r=GUILayoutUtility.GetRect(165,32);DrawSwatch(r,car.color,car.SpecialType==CarSpecialType.Locked?$"Hàng {j+1} · LOCK":car.SpecialType==CarSpecialType.Hidden?$"Hàng {j+1} · ?":$"Hàng {j+1} · ID {car.color}",pendingLinkCar==car,car.SpecialType!=CarSpecialType.Normal);RegisterCarConnection(car,r);
    DrawCarTrueColor(car);
    DrawCarSpecialControls(car);
    humans.TryGetValue(car.color,out int humanTotal);seats.TryGetValue(car.color,out int seatTotal);DrawBalanceLabel(BalanceText(humanTotal,seatTotal),BalanceColor(humanTotal,seatTotal));
    DrawCarLinkControls(car);
    EditorGUILayout.BeginHorizontal();GUILayout.Label("Ghế",GUILayout.Width(35));int quantity=Mathf.Clamp(EditorGUILayout.IntField(car.quantity),1,4096);if(quantity!=car.quantity){RecordToolUndo("Change car seats");car.quantity=quantity;}EditorGUILayout.EndHorizontal();
    using(new EditorGUI.DisabledScope(selectedCarColor<0)){if(GUILayout.Button("Đổi sang màu chọn")&&car.color!=selectedCarColor){RecordToolUndo("Change car color");car.color=selectedCarColor;}}
    EditorGUILayout.BeginHorizontal();using(new EditorGUI.DisabledScope(j==0)){if(GUILayout.Button("↑"))action=()=>{line.cars.RemoveAt(row);line.cars.Insert(row-1,car);};}using(new EditorGUI.DisabledScope(j==line.cars.Count-1)){if(GUILayout.Button("↓"))action=()=>{line.cars.RemoveAt(row);line.cars.Insert(row+1,car);};}
    using(new EditorGUI.DisabledScope(i==0)){if(GUILayout.Button("←"))action=()=>{line.cars.RemoveAt(row);carColumns[ci-1].cars.Add(car);};}using(new EditorGUI.DisabledScope(i==carColumns.Count-1)){if(GUILayout.Button("→"))action=()=>{line.cars.RemoveAt(row);carColumns[ci+1].cars.Add(car);};}EditorGUILayout.EndHorizontal();
    if(GUILayout.Button("Xóa xe"))action=()=>DeleteLinkedCar(line,car);EditorGUILayout.EndVertical();}
   using(new EditorGUI.DisabledScope(selectedCarColor<0)){if(GUILayout.Button("+ Đặt xe")){int id=selectedCarColor;humans.TryGetValue(id,out int h);seats.TryGetValue(id,out int s);action=()=>line.cars.Add(new CarData{color=id,quantity=Mathf.Max(1,h-s)});}}
   EditorGUILayout.EndVertical();}
  EditorGUILayout.EndHorizontal();DrawCarConnections();EditorGUILayout.EndScrollView();if(action!=null){RecordToolUndo("Edit car layout");action();Repaint();}
  DrawCarBalanceDock();
 }
 void DrawImageImport(){sourceImage=(Texture2D)EditorGUILayout.ObjectField("Ảnh nguồn",sourceImage,typeof(Texture2D),false);
  keepAspect=EditorGUILayout.Toggle("Giữ tỷ lệ ảnh",keepAspect);alphaThreshold=EditorGUILayout.Slider("Ngưỡng trong suốt",alphaThreshold,0,1);
  using(new EditorGUI.DisabledScope(sourceImage==null)){if(GUILayout.Button("Chuyển ảnh thành map")&&EditorUtility.DisplayDialog("Chuyển ảnh","Thay bản vẽ hiện tại? Xe vẫn giữ nguyên để bạn chỉnh số ghế.","Chuyển","Hủy")){try{var imported=ImagePaletteConverter.Convert(sourceImage,size,keepAspect,alphaThreshold,Palette);RecordToolUndo("Import human map image");colors=imported;mapKeys.Clear();RebuildPreview();}catch(Exception ex){EditorUtility.DisplayDialog("Nhập ảnh",ex.Message,"OK");}}}
 }
}

}
