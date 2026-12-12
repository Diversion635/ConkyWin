# BLOCK: NETWORK speed, IP, ping
alignment = top_right
gap_x = 20
gap_y = 429
minimum_width = 300
update_interval = 2
locale = en-US
font = Consolas 10
default_color = #D0D0D0
background = #000000
background_alpha = 150
padding = 10
margin = 6
block_icons = yes
layer = bottom

TEXT
${font Segoe UI 11 bold}${color #55AAFF}${icon network}${goto 24}NETWORK
${font}${color #8AA4C0}${icon download}${goto 24}Download${color #FFFFFF}${alignr}${net_down}
${color #8AA4C0}${icon upload}${goto 24}Upload${color #FFFFFF}${alignr}${net_up}
${color #8AA4C0}${icon globe}${goto 24}IP address${color #FFFFFF}${alignr}${ip}
${color #8AA4C0}${icon clock}${goto 24}Ping (8.8.8.8)${color #FFFFFF}${alignr}${ping 8.8.8.8}
