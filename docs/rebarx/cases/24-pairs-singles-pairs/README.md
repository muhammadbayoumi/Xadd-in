# 24: pairs, a short stretch of single bars, pairs

[Case 02](../02-lapped-bars/README.md) with these changed:

| Input | Case 02 | Here |
|---|---|---|
| Cage and its zones | 18,000 mm | **27,400 mm** |
| Main bars | 12 H25 | **24 H25 in pairs to 20,500, 12 single to 21,900, 24 in pairs to 27,400** |
| Maximum lifted cage length | blank | **24,000 mm** |

## The schedule by hand

- **The second bars run on:** they would stop at 20,500 and come back at 21,900, 1,400 apart, under a lap of 1,500. So it is pairs all the way (Z-04), 24 bars.
- **The joint:** the first bars are −1,000 to 11,000 and 9,500 to 21,500, a cage of 22,500, under 24,000. Both bars of a pair go on past it, so it is raised by the stagger, 1.3 × 1,500 = 1,950, to **19,550** (#1222), and K-15 says that the laps there, 18,050 to 19,550, are level.
- **Main bars:** one of a pair is 12,000 and 10,050, the other 10,050 and 12,000, and both end in 9,350: **24 of 12,000, 24 of 10,050 and 24 of 9,350** a pile.
- **Spiral:** a turn is 3,107.5 and a lap 576. Upper cage, 75 to 19,550: 129.83 + 1.5 turns and the lap = 408,697: **35 of 12,000 and one of 8,875**. Lower, to 27,400: 52.33 + 1.5 turns = 167,288: **14 of 12,000 and one of 7,375**.
- **Rings:** 75 to 26,075 at 2 m, and 27,400: **15** of 3,850.
- **Mass:** 14,331.1 kg for the four piles.

Before #2083 was fixed, RebarX read the single bars at 21,500 and left the joint there.

## What the print shows

RebarX gives this schedule exactly. The 24 bars of 12,000 share mark 01, the 24 of 10,050 share mark 02 and the 24 of 9,350 share mark 03. The 49 full spiral bars share mark 04. D-04 asks for a 13 mm spiral round bundled bars, which is so for this pile.

Above the first lap each pair starts with a 12,000 bar and a 10,050 bar. The elevation names them «12×2H25 · (01) + (02)». Where both bars have the same mark, the name reads «12×2H25».
