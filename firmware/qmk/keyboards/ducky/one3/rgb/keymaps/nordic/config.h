// Copyright 2026 ITViking-FIN
// SPDX-License-Identifier: GPL-2.0-or-later
#pragma once

// EEPROM space for this keymap's settings: 4 bytes + 3 per LED (user_config_t in keymap.c).
// It comes out of the 2 KB logical EEPROM, leaving about 650 bytes for VIA macros.
#define EECONFIG_USER_DATA_SIZE (4 + 114 * 3)
