# ANSWER
1. Bạn chọn game nào, và vì sao?
    - Mình chọn block out vì nó sát nhất với dạng game klotski và mình đã từng coi (một video ngẫu nhiên được đề xuất) và nó đã nằm trong TO DO list của mình khá lâu rồi
    - Link video: https://www.youtube.com/watch?v=YGLNyHd2w10
2. Bạn làm được gì, chưa làm được gì?
    - Làm được
        - Base game
        - Level builder
            - Set up câu đố trong scene
            - Import và export Json trong scene
            
            https://youtu.be/K-3pbyB0mxM
            
        - Hai perk level
            - Ghost exit: Exit thay đổi khi di chuyển các block xung quanh
            - Lock and key block: Block bị khóa cho tới khi key được kéo ra
        - 10 level
            - 3 Tutorial level
            - 2 Fun level
            - 5 Level chính
    - Chưa làm được
        - Visual còn đơn giản và bare bone, đa phần asset là unity default
        - Cân bằng level còn tệ, difficult curve từ màn 3 4 → 5 là quá cao
3. Màn 5 khó hơn màn 1 ở chỗ nào? Bạn tăng độ khó bằng cách nào?
    - Thêm 2 perk level (ghost exit, lock and key block) để màn chơi thêm các vùng bị khóa, và thêm layer vào cách giải level
    - Màn 1 thì ưu tiên kéo các block có thể giải được trước để giải thoát các block bị chăn bởi các block đó
    - Sau khi thêm ghost exit thì người chơi phải quan sát các cổng exit di chuyển và giải level theo các kích thước của block và nơi mà block đó có hợp và gần với exit ko
    - Thêm lock and key để khóa các vùng để người chơi ưu tiên giải các chìa khóa trước theo layer (Ở màn có key và lock được dùng để khóa các vùng, người chơi phải giải từng câu nhỏ để mở vùng tiếp theo)
    - Màn 5 kết hợp cả hai perk + kích thước lẫn lượng block tăng lên ⇒ Tăng độ khó
4. Nếu có thêm 1 tuần, bạn làm gì trước tiên?
    - Cân bằng lại level 3 4 5, đường cong độ khó của 3 4 rồi lên 5 là quá cao, dễ gây nản.
    - Bonus trong một tuần
        - Thêm các level mới (Tầm 5 level cho chẵn 10)
        - Thêm các perk level mới
            - Deadline zone: Khi có block ở trong này, deadline sẽ giảm nhanh hơn
            - Rotation block: Block sẽ xoay 90 độ khi di chuyển
        - Vẽ thêm asset và tuốt tát lại phần visual nhiều hơn
