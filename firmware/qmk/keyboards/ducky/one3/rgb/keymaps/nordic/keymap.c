// Copyright 2026 doombadroid (@doombadroid)
// Copyright 2026 the QuackLight authors (ISO keys, lighting settings over VIA, per-key colours)
// Nordic ISO variant: adds the two ISO keys (matrix 3,12 and 4,1).
// SPDX-License-Identifier: GPL-2.0-or-later

#include QMK_KEYBOARD_H

// clang-format off
const uint16_t PROGMEM keymaps[][MATRIX_ROWS][MATRIX_COLS] = {
    [0] = LAYOUT_all(
        KC_ESC, KC_F1, KC_F2, KC_F3, KC_F4, KC_F5, KC_F6, KC_F7, KC_F8, KC_F9, KC_F10, KC_F11, KC_F12, KC_PSCR, KC_SCRL, KC_PAUS, KC_CALC, KC_MUTE, KC_VOLD, KC_VOLU,
        KC_GRV, KC_1, KC_2, KC_3, KC_4, KC_5, KC_6, KC_7, KC_8, KC_9, KC_0, KC_MINS, KC_EQL, KC_BSPC, KC_INS, KC_HOME, KC_PGUP, KC_NUM, KC_PSLS, KC_PAST, KC_PMNS,
        KC_TAB, KC_Q, KC_W, KC_E, KC_R, KC_T, KC_Y, KC_U, KC_I, KC_O, KC_P, KC_LBRC, KC_RBRC, KC_BSLS, KC_DEL, KC_END, KC_PGDN, KC_P7, KC_P8, KC_P9, KC_PPLS,
        KC_CAPS, KC_A, KC_S, KC_D, KC_F, KC_G, KC_H, KC_J, KC_K, KC_L, KC_SCLN, KC_QUOT, KC_NUHS, KC_ENT, KC_P4, KC_P5, KC_P6,
        KC_LSFT, KC_NUBS, KC_Z, KC_X, KC_C, KC_V, KC_B, KC_N, KC_M, KC_COMM, KC_DOT, KC_SLSH, KC_RSFT, KC_UP, KC_P1, KC_P2, KC_P3, KC_PENT,
        KC_LCTL, KC_LGUI, KC_LALT, KC_SPC, KC_RALT, KC_RGUI, MO(1), KC_RCTL, KC_LEFT, KC_DOWN, KC_RGHT, KC_P0, KC_PDOT
    ),
    [1] = LAYOUT_all(
        QK_BOOT, KC_MYCM, KC_WHOM, KC_MAIL, KC_CALC, KC_MPRV, KC_MPLY, KC_MSTP, KC_MNXT, KC_MUTE, KC_VOLD, KC_VOLU, _______, _______, _______, _______, _______, _______, _______, _______,
        _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, RM_TOGG, RM_HUEU, RM_SATU, _______, _______, _______, _______,
        _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, RM_SPDD, RM_HUED, RM_SATD, _______, _______, _______, _______,
        _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______,
        _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, _______, RM_VALU, _______, _______, _______, _______,
        _______, GU_TOGG, _______, _______, _______, _______, _______, _______, RM_PREV, RM_VALD, RM_NEXT, KC_NUM, _______
    ),
};
// clang-format on

// ---------------------------------------------------------------------------------------------
// Settings of this keymap's own effects. They are set from the PC over VIA (custom channel 0) and
// kept in the EEPROM user datablock.
//
//   value 2  scanner tail length. 255 = the tail spans the whole keyboard, smaller = shorter.
//   value 3  scanner return speed in percent. The bar goes left to right, and comes back right to
//            left (towards Esc) at this percentage of that speed (150 = as on KITT).
//   value 4  per-key colours, by LED index.
//              set: [count, (led, r, g, b) x count], at most 7 per packet
//              get: [first led, count], at most 9 per packet; the reply carries (r, g, b) x count
//   value 5  set only: [r, g, b] for all LEDs.
//   value 6  seconds per constellation of the "twinkle stars" effect, 5 to 120. Firmware that answers this also
//            has the effects from number 31 on.
//   save     writes everything to the EEPROM.
//
// There is deliberately no request that restarts the keyboard into its bootloader: a firmware update
// must need someone at the keyboard (Fn + Esc, or D + L while plugging in), so that no program on the
// PC can start one by itself.
// ---------------------------------------------------------------------------------------------
#define SCANNER_TAIL_MIN 16
#define SCANNER_RETURN_MIN 50
#define SCANNER_RETURN_MAX 250
#define STAR_INTERVAL_MIN 5
#define STAR_INTERVAL_MAX 120
#define STAR_INTERVAL_DEFAULT 15
#define USER_CONFIG_MAGIC 0xD3

typedef struct PACKED {
    uint8_t magic; // USER_CONFIG_MAGIC once the block has been written
    uint8_t scanner_tail;
    uint8_t scanner_return;
    uint8_t star_interval; // 0 in settings stored by firmware from before this effect
    uint8_t led[RGB_MATRIX_LED_COUNT][3]; // r, g, b
} user_config_t;

_Static_assert(sizeof(user_config_t) == EECONFIG_USER_DATA_SIZE, "EECONFIG_USER_DATA_SIZE in config.h must match user_config_t");

static user_config_t user_config;

// read by the effects in rgb_matrix_user.inc
uint8_t scanner_tail   = 255;
uint8_t scanner_return = 150;
uint8_t star_interval  = STAR_INTERVAL_DEFAULT;
uint8_t (*const per_key_color)[3] = user_config.led;
uint8_t per_key_changes = 0;

static void user_config_defaults(void) {
    user_config.magic          = USER_CONFIG_MAGIC;
    user_config.scanner_tail   = 255;
    user_config.scanner_return = 150;
    user_config.star_interval  = STAR_INTERVAL_DEFAULT;
    for (uint8_t i = 0; i < RGB_MATRIX_LED_COUNT; i++) {
        user_config.led[i][0] = 0x8B; // violet
        user_config.led[i][1] = 0x5C;
        user_config.led[i][2] = 0xF6;
    }
}

void keyboard_post_init_user(void) {
    eeconfig_read_user_datablock(&user_config, 0, sizeof(user_config));
    if (user_config.magic != USER_CONFIG_MAGIC || user_config.scanner_tail < SCANNER_TAIL_MIN || user_config.scanner_return < SCANNER_RETURN_MIN || user_config.scanner_return > SCANNER_RETURN_MAX) {
        user_config_defaults();
    }
    scanner_tail   = user_config.scanner_tail;
    scanner_return = user_config.scanner_return;
    star_interval  = user_config.star_interval < STAR_INTERVAL_MIN || user_config.star_interval > STAR_INTERVAL_MAX ? STAR_INTERVAL_DEFAULT : user_config.star_interval;
}

#ifdef VIA_ENABLE
bool via_custom_value_command_user(uint8_t *data, uint8_t length) {
    // data = [ command_id, channel_id, value_id, value_data ]
    if (data[1] != id_custom_channel) return false;
    uint8_t command = data[0], value = data[2], *arg = &data[3];

    if (command == id_custom_save) {
        user_config.scanner_tail   = scanner_tail;
        user_config.scanner_return = scanner_return;
        user_config.star_interval  = star_interval;
        eeconfig_update_user_datablock(&user_config, 0, sizeof(user_config));
        return true;
    }
    if (command == id_custom_set_value) {
        switch (value) {
            case 2:
                scanner_tail = arg[0] < SCANNER_TAIL_MIN ? SCANNER_TAIL_MIN : arg[0];
                return true;
            case 3:
                scanner_return = arg[0] < SCANNER_RETURN_MIN ? SCANNER_RETURN_MIN : arg[0] > SCANNER_RETURN_MAX ? SCANNER_RETURN_MAX : arg[0];
                return true;
            case 4: {
                uint8_t count = arg[0] > 7 ? 7 : arg[0];
                for (uint8_t n = 0; n < count; n++) {
                    uint8_t *entry = &arg[1 + n * 4];
                    if (entry[0] < RGB_MATRIX_LED_COUNT) memcpy(user_config.led[entry[0]], &entry[1], 3);
                }
                per_key_changes++;
                return true;
            }
            case 5:
                for (uint8_t i = 0; i < RGB_MATRIX_LED_COUNT; i++) memcpy(user_config.led[i], arg, 3);
                per_key_changes++;
                return true;
            case 6:
                star_interval = arg[0] < STAR_INTERVAL_MIN ? STAR_INTERVAL_MIN : arg[0] > STAR_INTERVAL_MAX ? STAR_INTERVAL_MAX : arg[0];
                return true;
        }
        return false;
    }
    if (command == id_custom_get_value) {
        switch (value) {
            case 2:
                arg[0] = scanner_tail;
                return true;
            case 3:
                arg[0] = scanner_return;
                return true;
            case 6:
                arg[0] = star_interval;
                return true;
            case 4: {
                uint8_t first = arg[0], count = arg[1] > 9 ? 9 : arg[1];
                for (uint8_t n = 0; n < count; n++) {
                    if (first + n < RGB_MATRIX_LED_COUNT) memcpy(&arg[2 + n * 3], user_config.led[first + n], 3);
                }
                return true;
            }
        }
    }
    return false;
}
#endif
