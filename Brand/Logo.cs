namespace BlankLink.Brand;

// Registration in pixels of the approved 1254 x 1254 artwork. The 768 px
// working square is common to all layers, so the weave survives subpixel motion.
public static class Logo
{
    public const string Name = "Blank_link";
    public const string Back =
        "M253 259 H643 C756 259 823 331 823 439 C823 548 755 612 656 620 V521 "+
        "C733 500 738 361 632 361 H366 V526 H540 V625 H366 V775 H540 V881 H253 Z " +
        "M655 634 L773 573 C890 650 828 826 655 864 Z";
    public const string Stem = "M539 361 H656 V873 H1001 V995 H539 Z";
    public const string Weave = "M539 627 H657 C706 627 742 618 773 573 C875 642 846 758 658 758 H539 Z";
    public const string Data = Back+" "+Stem+" "+Weave;
}
