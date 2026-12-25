using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// One text cursor for the name, the room code and the chat line, because only one of them
// is ever being typed in. The line that is drawn turns the mouse into a cursor place.
public partial class VillageWalk
{
    int caret,anchor,firstShown,clicks;
    float editedAt,clickedAt=-1,repeatAt;
    bool pressText,dragText;
    Vector2 clickedPoint;
    KeyControl repeating;

    // A room list that is still loading is no reason to refuse your name.
    bool CanType=>page==Page.Classes || page==Page.Party && !party.live && !party.Mismatch && (!party.busy || party.browsing);
    bool Writing=>chatting || CanType && typing!=Item.None;
    string Typed
    {
        get=>chatting?chatText:typing==Item.Nick?party.nickname:typing==Item.Invite?joinCode:typing==Item.ClassName?classes[kit].Name:"";
        set
        {
            if(chatting) chatText=value;
            else if(typing==Item.Nick) party.nickname=value;
            else if(typing==Item.Invite) joinCode=value;
            else if(typing==Item.ClassName) classes[kit].Name=value;
        }
    }
    int TypedLimit=>chatting?120:typing==Item.Nick?16:typing==Item.ClassName?NightWatch.Kit.NameLength:40;

    void EditText(Item item)
    {
        typing=item;
        focus=-1;
        firstShown=0;
        MoveCaret(Typed.Length,false);
    }
    void MoveCaret(int to,bool extend)
    {
        caret=Mathf.Clamp(to,0,Typed.Length);
        anchor=extend?Mathf.Clamp(anchor,0,Typed.Length):caret;
        editedAt=Time.unscaledTime;
    }
    (int from,int to) Marked()
    {
        int length=Typed.Length;
        caret=Mathf.Clamp(caret,0,length);
        anchor=Mathf.Clamp(anchor,0,length);
        return (Mathf.Min(caret,anchor),Mathf.Max(caret,anchor));
    }
    void Erase(int from,int to)
    {
        if(to>from) Typed=Typed.Remove(from,to-from);
        MoveCaret(from,false);
    }
    void PartyChar(char c)
    {
        if(!Writing || char.IsControl(c)) return;
        if(!chatting)
        {
            bool allowed=char.IsLetterOrDigit(c) || (typing is Item.Nick or Item.ClassName?c==' ' || c=='_':c=='.' || c=='-');
            if(!allowed) return;
            if(typing==Item.Invite) c=char.ToUpperInvariant(c);
        }
        var (from,to)=Marked();
        if(Typed.Length-(to-from)>=TypedLimit) return;
        Erase(from,to);
        Typed=Typed.Insert(from,c.ToString());
        MoveCaret(from+1,false);
    }
    void Paste()
    {
        // A copied room code always replaces the old one.
        if(!chatting && typing==Item.Invite) Erase(0,Typed.Length);
        foreach(char c in GUIUtility.systemCopyBuffer.Trim()) PartyChar(c);
    }

    static bool WordChar(char c)=>char.IsLetterOrDigit(c) || c=='_';
    int WordStep(int at,int way)
    {
        string text=Typed;
        bool Inside()=>way>0?at<text.Length:at>0;
        char Next()=>text[way>0?at:at-1];
        while(Inside() && !WordChar(Next())) at+=way;
        while(Inside() && WordChar(Next())) at+=way;
        return at;
    }

    // Editing keys repeat while held, like in any other text field.
    bool Tap(KeyControl key)
    {
        float now=Time.unscaledTime;
        if(key.wasPressedThisFrame){repeating=key;repeatAt=now+.42f;return true;}
        if(!key.isPressed || repeating!=key || now<repeatAt) return false;
        repeatAt=now+.035f;
        return true;
    }
    bool EditKeys(Keyboard key)
    {
        if(!Writing) return false;
        // Right Alt also reports Ctrl on many European keyboards.
        bool ctrl=key.ctrlKey.isPressed && !key.rightAltKey.isPressed,shift=key.shiftKey.isPressed;
        var (from,to)=Marked();
        if(Tap(key.leftArrowKey)) MoveCaret(ctrl?WordStep(caret,-1):to>from && !shift?from:caret-1,shift);
        else if(Tap(key.rightArrowKey)) MoveCaret(ctrl?WordStep(caret,1):to>from && !shift?to:caret+1,shift);
        else if(key.homeKey.wasPressedThisFrame) MoveCaret(0,shift);
        else if(key.endKey.wasPressedThisFrame) MoveCaret(Typed.Length,shift);
        else if(Tap(key.backspaceKey)) Erase(to>from?from:ctrl?WordStep(caret,-1):Mathf.Max(0,caret-1),to);
        else if(Tap(key.deleteKey)) Erase(from,to>from?to:ctrl?WordStep(caret,1):Mathf.Min(Typed.Length,caret+1));
        else if(ctrl && key.aKey.wasPressedThisFrame){anchor=0;MoveCaret(Typed.Length,true);}
        else if(ctrl && (key.cKey.wasPressedThisFrame || key.xKey.wasPressedThisFrame))
        {
            if(to>from)
            {
                GUIUtility.systemCopyBuffer=Typed.Substring(from,to-from);
                if(key.xKey.wasPressedThisFrame) Erase(from,to);
            }
        }
        else if(ctrl && key.vKey.wasPressedThisFrame) Paste();
        else return false;
        return true;
    }

    // One click places the cursor, two select a word, three select everything.
    void PressText()
    {
        bool again=Time.unscaledTime-clickedAt<.4f && (pointer-clickedPoint).sqrMagnitude<64;
        clicks=again?clicks%3+1:1;
        clickedAt=Time.unscaledTime;
        clickedPoint=pointer;
        pressText=dragText=true;
    }

    // Draws the line being typed: marked text, cursor, and the part of it that fits.
    void EditLine(float x,float y,float w,float h,int size)
    {
        string text=Typed;
        // The bar keeps spaces at the end from being measured as nothing.
        float bar=overlay.Measure("|",size);
        float Edge(int i)=>i==0?0:overlay.Measure(text.Substring(0,i)+"|",size)-bar;
        Marked();
        firstShown=Mathf.Clamp(firstShown,0,text.Length);
        if(pressText || dragText)
        {
            float at=pointer.x-x+Edge(firstShown);
            int hit=0;
            while(hit<text.Length && at>(Edge(hit)+Edge(hit+1))*.5f) hit++;
            if(!pressText){if(hit!=caret) MoveCaret(hit,true);}
            else if(clicks==1) MoveCaret(hit,Keyboard.current?.shiftKey.isPressed==true);
            else
            {
                int from=0,to=text.Length;
                if(clicks==2)
                {
                    for(from=to=hit;from>0 && WordChar(text[from-1]);) from--;
                    while(to<text.Length && WordChar(text[to])) to++;
                }
                anchor=from;
                MoveCaret(to,true);
                dragText=false;
            }
            pressText=false;
        }
        if(caret<firstShown) firstShown=caret;
        while(firstShown<caret && Edge(caret)-Edge(firstShown)>w) firstShown++;
        while(firstShown>0 && Edge(text.Length)-Edge(firstShown-1)<=w) firstShown--;
        float shift=Edge(firstShown);
        int last=text.Length;
        while(last>firstShown && Edge(last)-shift>w+1) last--;
        var mark=Marked();
        float tall=size*1.35f,top=y+(h-tall)*.5f+1;
        if(mark.to>mark.from)
        {
            float left=Mathf.Max(0,Edge(mark.from)-shift),right=Mathf.Min(w,Edge(mark.to)-shift);
            Fill(x+left,top,right-left,tall,Theme.Sign);
        }
        Caption(x,y,w+24,h,text.Substring(firstShown,last-firstShown),size,Theme.Chalk);
        if(Mathf.Repeat(Time.unscaledTime-editedAt,1.06f)<.6f) Fill(x+Edge(caret)-shift-1,top,2,tall,Theme.Chalk);
    }
}
