from PIL import Image
bg=(120,104,112,255)
b=Image.open('Campfire/CampfireBack.png').convert('RGBA'); f=Image.open('Campfire/CampfireFront.png').convert('RGBA'); fl=Image.open('Campfire/CampfireFlame_1.png').convert('RGBA')
W=max(b.width,f.width,fl.width); H=max(b.height,f.height,fl.height)
c=Image.new('RGBA',(W,H),bg)
for im in (b,fl,f): c.alpha_composite(im,((W-im.width)//2,H-im.height))
c.save('RefCut/_v_fire.png'); print(b.size,f.size,fl.size)
