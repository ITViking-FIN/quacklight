// Copyright 2026 doombadroid (@doombadroid)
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

// Scanner effect settings, set from the PC over VIA (custom channel 0) and kept in the user EEPROM word.
//   value 2: tail length. 255 = the tail spans the whole keyboard, smaller = shorter.
//   value 3: return speed in percent. The bar goes left to right, and comes back right to left
//            (towards Esc) at this percentage of that speed (150 = half as fast again, as on KITT).
#define SCANNER_TAIL_MIN 16
#define SCANNER_RETURN_MIN 50
#define SCANNER_RETURN_MAX 250
uint8_t scanner_tail   = 255;
uint8_t scanner_return = 150;

static void scanner_store(void) {
    eeconfig_update_user(scanner_tail | (uint32_t)scanner_return << 8);
}

void keyboard_post_init_user(void) {
    uint32_t stored = eeconfig_read_user();
    uint8_t  tail = stored & 0xFF, ret = (stored >> 8) & 0xFF;
    scanner_tail   = tail >= SCANNER_TAIL_MIN ? tail : 255;
    scanner_return = (ret >= SCANNER_RETURN_MIN && ret <= SCANNER_RETURN_MAX) ? ret : 150;
}

void eeconfig_init_user(void) {
    scanner_tail   = 255;
    scanner_return = 150;
    scanner_store();
}

#ifdef VIA_ENABLE
bool via_custom_value_command_user(uint8_t *data, uint8_t length) {
    // data = [ command_id, channel_id, value_id, value_data ]
    if (data[1] != id_custom_channel) return false;
    if (data[0] == id_custom_save) {
        scanner_store();
        return true;
    }
    uint8_t *setting = data[2] == 2 ? &scanner_tail : data[2] == 3 ? &scanner_return : NULL;
    if (!setting) return false;
    if (data[0] == id_custom_set_value) {
        uint8_t v = data[3];
        if (data[2] == 2) {
            if (v < SCANNER_TAIL_MIN) v = SCANNER_TAIL_MIN;
        } else {
            if (v < SCANNER_RETURN_MIN) v = SCANNER_RETURN_MIN;
            if (v > SCANNER_RETURN_MAX) v = SCANNER_RETURN_MAX;
        }
        *setting = v;
        return true;
    }
    if (data[0] == id_custom_get_value) {
        data[3] = *setting;
        return true;
    }
    return false;
}
#endif
