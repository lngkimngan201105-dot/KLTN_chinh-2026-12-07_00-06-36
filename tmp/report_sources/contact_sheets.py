from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import sys, math

src=Path(sys.argv[1]); out=Path(sys.argv[2]); out.mkdir(parents=True,exist_ok=True)
files=sorted(src.glob('page-*.png'), key=lambda p:int(p.stem.split('-')[-1]))
font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',22)
for batch in range(math.ceil(len(files)/8)):
    subset=files[batch*8:(batch+1)*8]; thumbs=[]
    for p in subset:
        im=Image.open(p).convert('RGB'); im.thumbnail((390,540)); thumbs.append((p,im.copy()))
    sheet=Image.new('RGB',(1640,1180),'#d9d9d9'); d=ImageDraw.Draw(sheet)
    for i,(p,im) in enumerate(thumbs):
        x=20+(i%4)*405; y=45+(i//4)*570; sheet.paste(im,(x,y)); d.text((x,y-30),p.stem,font=font,fill='black')
    sheet.save(out/f'contact-{batch+1}.jpg',quality=90)
print(len(files),len(list(out.glob('contact-*.jpg'))))
