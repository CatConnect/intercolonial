import sys
from PIL import Image
out,cols,*fs=sys.argv[1:]; cols=int(cols)
ims=[Image.open(f).convert("RGB") for f in fs]; w=1920//cols
ims=[i.resize((w,int(i.height*w/i.width)),Image.LANCZOS) for i in ims]; h=max(i.height for i in ims)
m=Image.new("RGB",(w*cols,h*((len(ims)+cols-1)//cols)))
for k,i in enumerate(ims): m.paste(i,((k%cols)*w,(k//cols)*h))
m.save(out)
