# BLOCK: DISKS C: and D:
alignment = top_right
gap_x = 20
gap_y = 298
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
${font Segoe UI 11 bold}${color #55AAFF}${icon disk}${goto 24}DISKS
${font}${color #8AA4C0}C:${color #FFFFFF}${alignr}${fs_free C:} free / ${fs_size C:}
${color #55AAFF}${fsbar C: 280}
${color #8AA4C0}D:${color #FFFFFF}${alignr}${fs_free D:} free / ${fs_size D:}
${color #55AAFF}${fsbar D: 280}
