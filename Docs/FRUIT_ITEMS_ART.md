# Mười vật phẩm Fruit Streak

[Bản đối chiếu](FRUIT_ITEMS_PREVIEW.png) có ba hàng. Hàng đầu là ảnh cũ, hàng giữa là ảnh mới ở 96 px, hàng cuối là ảnh mới ở 64 px trên nền tối. Đây là bản xem sprite trước khi áp dụng viền của Unity.

Dùng imagegen tích hợp với nền trong suốt cho từng vật phẩm. Ảnh thứ nhất là PNG ban đầu trong `Assets/Resources/FruitSwipeArt/Sprites/Fruits/`. Ảnh thứ hai là mẫu trong `Flower-Streak-Art/assets/sprites/juice_sort/` của ZIP. Mỗi câu lệnh ghép phần mở đầu, mô tả riêng và phần chỉ dẫn chung bên dưới. Giữ tỉ lệ gốc khi xuất về 256 × 256 px.

## Phần mở đầu

Use case: style-transfer. Single production Unity mobile puzzle item sprite. First input is the original ITEM to redraw. Second input flower is ONLY the art direction reference for soft painted shading, bevel, light and finish. Render only the item from the first input.

## Mô tả riêng

### fruit_0_red.png · flower_red.png

One bright ruby-red ripe STRAWBERRY with a rounded heart shape, a plump green leaf cap with a little upright stem and just 7 to 9 simple tiny golden oval seeds in shallow dimples. Match the red shading of the red flower.

### fruit_1_yellow.png · flower_yellow.png

A single connected bunch of TWO short, plump, gently curved bright sunshine yellow BANANAS sharing one thick stem at the upper right, their two little rounded brown tips at the left, as in image 1. Keep the bananas bright golden yellow, make them feel thick and pillowy with subtle orange occlusion in the crease between them.

### fruit_2_blue.png · flower_blue.png

One round rich royal blue BLUEBERRY with a small dark indigo five-pointed recessed blueberry blossom scar at upper center, in the same orientation as image 1. Distinct saturated cobalt blue with light cornflower-blue highlights where the light strikes. Smooth and simple.

### fruit_3_green.png · flower_green.png

One plump lime-green PEAR, narrower upper neck and rounded bulbous bottom. Tiny warm short stem and one small deeper green leaf at its top right, same cutely tilted silhouette. Bright grassy apple green with a luminous yellow-green highlight.

### fruit_4_purple.png · flower_purple.png

One compact plump cluster of 7-8 round plump juicy violet purple GRAPES, broad at the top and narrower at bottom. Distinct deep saturated violet purple spheres shaded individually, small short brown stem and one tiny green leaf at top. No other leaves.

### fruit_5_orange.png · flower_orange.png

One thick juicy orange citrus crescent WEDGE tilted as in image 1, higher on left, bright tangerine peel on the outside of the lower curved edge, five large softly inflated orange pulp segments separated by narrow light golden pith. A single piece. Rich saturated tangerine orange.

### fruit_6_cyan.png · flower_teal.png

One smooth bright turquoise cyan ICE POP on a short wooden stick tilted towards upper right, two softly indented long parallel rounded grooves. Bright aqua teal like the reference, golden tan stick bottom left. No drips.

### fruit_7_pink.png · flower_pink.png

One chunky adorable triangular slice of vivid strawberry-pink layer CAKE with rounded pink icing dripping over the edge, two light warm sponge layers and a thin layer of pink filling. One small dollop of white cream supporting a tiny red strawberry with leaves on top. Pink must dominate. Three-quarter view from slightly above to see top and front edge as in image 1.

### fruit_8_lavender.png · flower_lavender.png

A plump ring DONUT with pale LAVENDER lilac frosting, an open transparent center hole and a single soft swirl of very light lilac icing and 5 tiny colorful sprinkles. A little golden brown dough visible at bottom. Follow the round silhouette of image 1, viewed from slightly above. Make light pastel lavender the dominant hue, distinct from dark grape purple.

### fruit_9_cream.png · flower_cyan.png

One upright vanilla soft-serve ICE CREAM CONE. A creamy ivory white swirl tapering to a curved tip in three plump soft tiers atop a small golden waffle cone, with 5 tiny pastel sprinkles. Warm buttery cream and pale vanilla are dominant. Keep the original proportions and creamy palette of image 1, ignore the blue color of the flower.

## Chỉ dẫn chung

Art direction: match the second image's premium casual puzzle game look very closely. A sculpted satin airbrushed 2.5D icon, large simple volumes, extremely smooth color gradients, soft broad cloudy luminous upper left highlights which blend into the saturated local color, gentle warm reflected light and deeper same-hue shadows at bottom edge. Very soft ambient occlusion in recesses. No black outlines or contour strokes. Remove the old flat white vector shine dots and hard white graphic reflections, avoid glitter and stars. Clean, toy-like, highly readable at 64px. Preserve the identity, dominant color, orientation and approximate proportions of the first item. Absolutely no flower or petals, no added objects, no words, no border, no ground shadow, no haze, no surrounding glow. A single isolated centered fully opaque item with clean antialiased edge on actual transparent background. Square frame. Entire silhouette visible, including stem. Fill approximately 88% of the frame on longest axis with even transparent padding.
