using System.Numerics;
using System.Globalization;
using Meitou.Data.Ui;

namespace Fanfare;

// Bind the native HUD once. Only drawing primitives, no interactive widgets.
internal sealed class Banner
{
    readonly object canvas;
    readonly Action<string,UiRect,float,Vector4,float,bool> text;
    readonly Action<UiRect,Vector4,Vector4,float> gradient;
    readonly Action<UiRect> push;
    readonly Action pop;
    readonly Func<string,float,float,float,bool,string> fit;
    static Banner? current;
    internal Banner(object c)
    {
        canvas = c;
        var r = c.GetType().GetProperty("Renderer")!.GetValue(c)!;
        T Bind<T>(object o,string name) where T : Delegate =>
            o.GetType().GetMethod(name)!.CreateDelegate<T>(o);
        text = Bind<Action<string,UiRect,float,Vector4,float,bool>>(c,"DrawCenteredText");
        gradient = Bind<Action<UiRect,Vector4,Vector4,float>>(r,"GradientRect");
        push = Bind<Action<UiRect>>(r,"PushClip");
        pop = Bind<Action>(r,"PopClip");
        fit = Bind<Func<string,float,float,float,bool,string>>(r,"FitText");
    }

    internal static void Draw(object c,float width,float height,(Notice Item,float Age) frame)
    {
        if (current?.canvas != c) current = new Banner(c);
        current.Paint(width,height,frame.Item,frame.Age);
    }
    static float Unit(float x) => Math.Clamp(x,0,1);
    static float Ease(float x) => 1-MathF.Pow(1-Unit(x),3);

    // The integer readout increases monotonically. Each wheel starts to turn just
    // before its carry, so 999 rolls into 1,000 together. Preserve exact long endpoints.
    internal static (long Value,double Fraction) Count(long cats,float age)
    {
        decimal remaining = (decimal)(1-Unit((age-.22f)/1.55f));
        decimal value = cats*(1-remaining*remaining*remaining);
        return ((long)value,(double)(value-(long)value));
    }

    void Paint(float w,float h,Notice item,float age)
    {
        float s = Math.Min(w/660,h/900), x=w/2, y=h*.415f + 18*s*(1-Ease(age/.36f));
        float alpha=Unit(age/.18f)*Unit((3.4f-age)/.55f);
        bool both=item.Title.Length>0 && item.Cats>0;
        UiRect Box(float cx,float cy,float width,float height) =>
            new(x+(cx-width/2)*s,y+(cy-height/2)*s,width*s,height*s);
        Vector4 Ink(float r,float g,float b,float a=1) => new(r,g,b,a*alpha);
        bool recruit=item.Label=="NEW RECRUIT";
        var gold = recruit ? Ink(.54f,1,.91f) : Ink(1,.81f,.39f);
        var ivory=Ink(1,.97f,.84f);
        var dark=Ink(.074f,.038f,.016f,.92f);
        float pulse=Unit(1-Math.Abs(age-(item.Cats>0?1.82f:.58f))/.24f);
        float head=both?-76:-45;

        // Outline each glyph so the world stays visible between strokes.
        void Letter(string str,float cx,float cy,float width,float height,float size,Vector4 color,float space=0)
        {
            float d=Math.Max(1/s,size*.036f);
            void Layer(float dx,float dy,Vector4 ink) =>
                text(str,Box(cx+dx,cy+dy,width,height),size*s,ink,space*s,false);
            Layer(0,d*2,dark);
            Layer(-d,0,dark); Layer(d,0,dark); Layer(0,-d,dark); Layer(0,d,dark);
            Layer(0,0,color);
        }
        void Stroke(float cx,float cy,float width,float height,Vector4 ink)
        {
            gradient(Box(cx,cy,width,height),ink,ink,0);
        }
        void Star(float cx,float cy,float radius,float strength)
        {
            var light=ivory with { W=alpha*strength };
            var edge=gold with { W=alpha*strength };
            Stroke(cx,cy,2*radius,1.5f,edge);
            Stroke(cx,cy,1.5f,2.6f*radius,edge);
            for(int i=-3;i<=3;i++)
                Stroke(cx,cy+i*radius*.13f,(4-Math.Abs(i))*radius*.22f,radius*.14f,light);
        }

        // A central star opens into two tapered wings, with sparks drifting off the tips.
        float open=Ease(age/.62f), top=head-36;
        if(open>0)
        {
            for(int side=-1;side<=1;side+=2)
            {
                for(int tier=0;tier<3;tier++)
                {
                    float length=(218-70*tier)*open;
                    float center=side*(22+length/2);
                    Stroke(center,top+tier*5+1,length,2,dark);
                    Stroke(center,top+tier*5,length,2.2f-.48f*tier,gold);
                }
                Star(side*(28+218*open),top,5*open,1);
                for(int i=0;i<12;i++)
                {
                    float t=Unit((age-.06f*i)/1.8f);
                    if(t<=0 || t>=1) continue;
                    float dx=side*(42+Ease(t)*(85+i*17));
                    float dy=top+(i%5-2)*16*t-42*t*t;
                    float glint=MathF.Sin(t*MathF.PI);
                    if(i%4==0) Star(dx,dy,4*glint,glint);
                    else Stroke(dx,dy,2,3,gold with { W=glint*alpha });
                }
            }
            Star(0,top,(16+5*pulse)*open,1);
        }
        if(age<.1f) return;
        Letter(item.Label,0,head,620,46,30,gold,4+3*(1-open));
        if(item.Title.Length>0)
        {
            float size=(both?46:59)*(1+.05f*pulse);
            string name=fit(item.Title.ReplaceLineEndings(" "),590*s,size*s,0,false);
            Letter(name,0,both?-15:24,610,78,size,ivory);
        }
        if(item.Cats<=0) return;
        float cy=both?58:26;
        var (value,frac)=Count(item.Cats,age);
        string format=item.Cats.ToString("N0",CultureInfo.InvariantCulture);
        float pitch=Math.Min(both?41:52,540f/(format.Length+2))*(1+.095f*pulse);
        float step=1.8f*pitch, right=(format.Length-1)*pitch/2;
        Letter("+",-right-pitch,cy,pitch,step,pitch,gold);
        Letter("c",right+pitch,cy,pitch,step,pitch,gold);
        if(pulse>0)
            for(int side=-1;side<=1;side+=2)
                Star(side*(right+pitch*1.7f+40*Ease((age-1.58f)/.48f)),cy,13*pulse,pulse);
        push(Box(0,cy,format.Length*pitch,step));
        try
        {
            long place=1;
            for(int i=format.Length-1;i>=0;i--)
            {
                float cx=i*pitch-right;
                void Glyph(string str,float offset) =>
                    Letter(str,cx,cy+offset,pitch,step,pitch*1.46f,Vector4.Lerp(ivory,gold,pulse));
                if(format[i]==',') { Glyph(",",0); continue; }
                int digit=(int)(value/place%10);
                float roll=value%place==place-1 ? (float)frac : 0;
                Glyph(digit.ToString(),-roll*step);
                if(roll>0) Glyph(((digit+1)%10).ToString(),(1-roll)*step);
                if(i>0) place*=10;
            }
        }
        finally { pop(); }
    }
}
