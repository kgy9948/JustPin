// PinbNow 부팅 애니메이션 장면 (NowKit/Boot/gen_boot.py 가 만든 파일. 고치려면 거기서)
internal static class BootScene
{
    public static readonly int Light = 0xFFA63A, Dark = 0x6A2BC4, Ms = 980;
    public static readonly string[] Parts =
    {
        "S|M33,56V51a21,21 0 0,1 42,0V56|tr 70 400 0 1 io",
        "S|M34,67L47.5,75|a 160 300 0 1;p 34 67;r 560 630 0 -58;r 680 820 0 58 io",
        "S|M74,67L60.5,75|a 160 300 0 1;p 74 67;r 560 630 0 58;r 680 820 0 -58 io",
        "F|M46.5,53a7.5,7.5 0 1,0 15.0,0a7.5,7.5 0 1,0 -15.0,0z|y 260 590 -44 16 i;y 590 840 0 -16 b;a 260 320 0 1",
        "W|600",
    };
}
