import sys, glob
from PIL import Image
names = sys.argv[1:]
for n in names:
    ims=[]
    for v,(w,h) in [('front',(640,960)),('34',(640,960)),('back',(640,960)),('head',(640,640))]:
        im=Image.frombytes('RGB',(w,h),open(f'out/{n}_{v}.raw','rb').read())
        if v=='head': 
            im2=Image.new('RGB',(640,960),(5,6,8)); im2.paste(im,(0,160)); im=im2
        ims.append(im)
    W=sum(i.width for i in ims); s=Image.new('RGB',(W,960))
    x=0
    for i in ims: s.paste(i,(x,0)); x+=i.width
    s=s.resize((W*3//4, 720), Image.LANCZOS)
    s.save(f'out/{n}.png')
print('ok')
