from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import math

OUT = Path(__file__).resolve().parents[2] / "output" / "report_assets"
OUT.mkdir(parents=True, exist_ok=True)
BLUE="#174A7E"; LIGHT="#EAF2F8"; MID="#8DB3D3"; ORANGE="#D97706"; GRAY="#475569"; WHITE="#FFFFFF"
FONT_PATH="C:/Windows/Fonts/times.ttf"; BOLD_PATH="C:/Windows/Fonts/timesbd.ttf"

def font(n,b=False): return ImageFont.truetype(BOLD_PATH if b else FONT_PATH,n)
def new(w,h):
    im=Image.new("RGB",(w,h),WHITE); return im,ImageDraw.Draw(im)
def centered(d,xy,text,f,fill="#111827"):
    bb=d.multiline_textbbox((0,0),text,font=f,align="center",spacing=5)
    d.multiline_text((xy[0]-(bb[2]-bb[0])/2,xy[1]-(bb[3]-bb[1])/2),text,font=f,fill=fill,align="center",spacing=5)
def box(d,x,y,w,h,text,fill=LIGHT,edge=BLUE,fs=26):
    d.rounded_rectangle((x,y,x+w,y+h),radius=16,fill=fill,outline=edge,width=4); centered(d,(x+w/2,y+h/2),text,font(fs))
def arrow(d,a,b,label=""):
    d.line((*a,*b),fill=GRAY,width=4); ang=math.atan2(b[1]-a[1],b[0]-a[0]); s=18
    p1=(b[0]-s*math.cos(ang-.5),b[1]-s*math.sin(ang-.5)); p2=(b[0]-s*math.cos(ang+.5),b[1]-s*math.sin(ang+.5))
    d.polygon([b,p1,p2],fill=GRAY)
    if label: centered(d,((a[0]+b[0])/2,(a[1]+b[1])/2-18),label,font(20),GRAY)
def title(d,w,text): centered(d,(w/2,55),text,font(38,True),BLUE)
def save(im,name): im.save(OUT/name,dpi=(220,220))

im,d=new(1800,1080); title(d,1800,"KIẾN TRÚC LOGIC CỦA SẢN PHẨM")
box(d,630,120,540,120,"Giao diện điều phối\nOnGUI và phím 1 / 2","#DCEBFA")
box(d,90,390,420,135,"Mô phỏng giao thông\nCityTrafficFlow"); box(d,690,390,420,135,"Kịch bản cứu hộ\nEmergencyScenarioSystem","#FFF0D8",ORANGE)
box(d,1290,390,420,135,"Sự cố công trình\nBuildingFireSystem")
box(d,90,670,420,135,"NPC đô thị\nWaypoint và FSM"); box(d,690,670,420,135,"Vật lý và phát hiện\nCollider BoxCast NavMesh")
box(d,1290,670,420,135,"Trình diễn\nURP VFX LineRenderer"); box(d,630,900,540,110,"Scene NewMap\nPrefab Material Asset")
for a,b in [((900,240),(900,390)),((510,458),(690,458)),((1110,458),(1290,458)),((300,525),(300,670)),((900,525),(900,670)),((1500,525),(1500,670)),((300,805),(700,930)),((900,805),(900,900)),((1500,805),(1100,930))]: arrow(d,a,b)
save(im,"architecture.png")

im,d=new(1800,900); title(d,1800,"MÁY TRẠNG THÁI HỮU HẠN CỦA KỊCH BẢN CỨU HỘ")
states=[(50,220,"Waiting\nTheo dõi 2 giây"),(380,220,"Dispatch\nĐiều phối 60 giây"),(760,220,"Suppressing\nDập lửa 7 giây"),(1190,220,"Succeeded\nHoàn tất"),(1190,485,"TimedOut\nHết giờ"),(1190,700,"RouteBlocked\nTắc đường")]
for x,y,t in states: box(d,x,y,300,120,t,"#F8FAFC",ORANGE if x in (380,760) else BLUE,25)
arrow(d,(350,280),(380,280),"t ≥ 2"); arrow(d,(680,280),(760,280),"Hai xe đến"); arrow(d,(1060,280),(1190,280),"Đủ 7 giây")
arrow(d,(900,340),(1190,545),"Hết 60 giây"); arrow(d,(900,340),(1190,760),"Bị chặn ≥ 8 giây")
save(im,"fire_fsm.png")

im,d=new(1500,1500); title(d,1500,"NĂM TUYẾN VÀ BỐN NÚT GIAO TRONG NEWMAP")
ox,oy,scale=750,760,8.1
def pt(x,z): return ox+x*scale,oy-z*scale
routes=[("Ngoài ngược chiều",[(54,-69),(54,69),(-54,69),(-54,-69),(54,-69)],BLUE),("Trong thuận chiều",[(-50,-65),(-50,65),(50,65),(50,-65),(-50,-65)],"#2E8B57"),("Trung tâm Bắc",[(-54,-69),(-5.85,-69),(-5.85,69),(-54,69),(-54,-69)],ORANGE),("Trung tâm Nam",[(-50,-65),(-50,65),(-10.8,65),(-10.8,-65),(-50,-65)],"#7C3AED"),("Kết nối Tây",[(-54,-69),(-5.85,-69),(-5.85,24.05),(-54,24.05),(-54,-69)],"#C2410C")]
for name,pts,c in routes: d.line([pt(*p) for p in pts],fill=c,width=9,joint="curve")
for i,(x,z) in enumerate([(-7.5,67.5),(-7.5,-67.5),(-52.5,22.5),(-7.5,22.5)],1):
    px,py=pt(x,z); d.rectangle((px-28,py-28,px+28,py+28),fill="#FDE68A",outline="#92400E",width=3); centered(d,(px,py),str(i),font(22,True))
for i,(name,_,c) in enumerate(routes):
    x=90+(i%3)*480; y=1320+(i//3)*65; d.line((x,y,x+70,y),fill=c,width=8); d.text((x+85,y-18),name,font=font(23),fill="#111827")
save(im,"traffic_routes.png")

im,d=new(1800,1050); title(d,1800,"TRÌNH TỰ XỬ LÝ MỘT CA CHÁY")
cols=[(180,"Người chơi"),(620,"EmergencyScenario"),(1060,"FireResponse"),(1500,"Vật lý và hiệu ứng")]
for x,label in cols: centered(d,(x,130),label,font(28,True),BLUE); d.line((x,180,x,950),fill=MID,width=3)
events=[(250,620,1060,"Advance Δt"),(360,620,1500,"Tạo lửa và ô đỗ"),(470,180,620,"Nhấn 1 hoặc 2"),(580,620,1060,"Dispatch xe"),(690,620,1500,"BoxCast và di chuyển"),(800,1500,1060,"Arrive hoặc Block"),(910,1060,620,"Succeeded hoặc lỗi")]
for y,x1,x2,label in events: arrow(d,(x1,y),(x2,y),label)
save(im,"sequence.png")

im,d=new(1800,1000); title(d,1800,"QUY MÔ CÁC MÔ ĐUN MÃ NGUỒN TỰ XÂY DỰNG")
items=[("Giao thông",543,BLUE),("Cứu hộ",412,MID),("Cháy công trình",218,ORANGE),("FSM NPC",149,"#64748B"),("NPC đi bộ",120,"#4C956C"),("Vật cản",31,"#A3A3A3"),("Người chơi",21,"#334155")]
for i,(name,val,c) in enumerate(items):
    y=140+i*115; d.text((80,y+20),name,font=font(27),fill="#111827"); w=int(val/600*1300); d.rounded_rectangle((350,y,350+w,y+65),radius=12,fill=c); d.text((365+w,y+14),str(val),font=font(25,True),fill="#111827")
save(im,"code_metrics.png")
print(OUT)
