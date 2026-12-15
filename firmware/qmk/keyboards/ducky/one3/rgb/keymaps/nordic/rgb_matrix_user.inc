// Copyright 2026 ITViking-FIN
// SPDX-License-Identifier: GPL-2.0-or-later
//
// Extra lighting effects for this keymap. They are numbered after QMK's built-in effects.

RGB_MATRIX_EFFECT(PINWHEEL_BLADES)

#ifdef RGB_MATRIX_CUSTOM_EFFECT_IMPLS

// QMK's "rainbow pinwheels" colours, with three dark blades on each of the two wheels so the
// rotation is easy to see. The blades turn together with the colours.
static bool PINWHEEL_BLADES(effect_params_t* params) {
    RGB_MATRIX_USE_LIMITS(led_min, led_max);

    uint16_t time      = scale16by8(g_rgb_timer, rgb_matrix_config.speed / 4);
    int8_t   cos_value = cos8(time) - 128;
    int8_t   sin_value = sin8(time) - 128;

    for (uint8_t i = led_min; i < led_max; i++) {
        RGB_MATRIX_TEST_LED_FLAGS();
        // position relative to the centre of the nearer wheel; the right wheel mirrors the left
        int16_t dx = 56 - abs8(g_led_config.point[i].x - k_rgb_matrix_center.x);
        int16_t dy = g_led_config.point[i].y - k_rgb_matrix_center.y;

        hsv_t hsv = rgb_matrix_config.hsv;
        hsv.h += (dy * 3 * sin_value + dx * 3 * cos_value) / 128;

        uint8_t blade = sin8((uint8_t)((atan2_8(dy, dx) - (uint8_t)time) * 3));
        if (blade < 96) {
            hsv.v = scale8(hsv.v, blade * 8 / 3); // fades to black in the middle of a blade
        }

        rgb_t rgb = rgb_matrix_hsv_to_rgb(hsv);
        rgb_matrix_set_color(i, rgb.r, rgb.g, rgb.b);
    }
    return rgb_matrix_check_finished_leds(led_max);
}

#endif // RGB_MATRIX_CUSTOM_EFFECT_IMPLS
