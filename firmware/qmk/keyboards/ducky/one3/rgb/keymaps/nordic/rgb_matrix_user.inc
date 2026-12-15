// Copyright 2026 ITViking-FIN
// SPDX-License-Identifier: GPL-2.0-or-later
//
// Extra lighting effects for this keymap. They are numbered after QMK's built-in effects.

RGB_MATRIX_EFFECT(PINWHEEL_BLADES)
RGB_MATRIX_EFFECT(BAND_VAL_REVERSE)
RGB_MATRIX_EFFECT(CYCLE_RIGHT_LEFT)
RGB_MATRIX_EFFECT(SCANNER)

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

// QMK's "band val" (a bar of the chosen colour sweeping left to right), going right to left.
static hsv_t BAND_VAL_REVERSE_math(hsv_t hsv, uint8_t i, uint8_t time) {
    int16_t v = hsv.v - abs(scale8(g_led_config.point[i].x, 228) + 28 - (uint8_t)(255 - time)) * 8;
    hsv.v     = scale8(v < 0 ? 0 : v, hsv.v);
    return hsv;
}

static bool BAND_VAL_REVERSE(effect_params_t* params) {
    return effect_runner_i(params, &BAND_VAL_REVERSE_math);
}

// QMK's "cycle left right" (rainbow wave), going right to left.
static hsv_t CYCLE_RIGHT_LEFT_math(hsv_t hsv, uint8_t i, uint8_t time) {
    hsv.h = g_led_config.point[i].x + time;
    return hsv;
}

static bool CYCLE_RIGHT_LEFT(effect_params_t* params) {
    return effect_runner_i(params, &CYCLE_RIGHT_LEFT_math);
}

// A bar of the chosen colour bouncing between the left and right edge. Each column lights fully when
// the bar passes and then fades with time. scanner_tail (keymap.c) sets how long that takes: at 255,
// when the bar reaches the far edge, the edge it started from is down to about 8 %.
extern uint8_t scanner_tail;

static hsv_t SCANNER_math(hsv_t hsv, uint8_t i, uint8_t time) {
    uint8_t column      = scale8(g_led_config.point[i].x, 145); // 0..127: when the bar passes, going right
    uint8_t since_right = time - column;                        // time since the rightward pass
    uint8_t since_left  = time - (uint8_t)(255 - column);       // time since the leftward pass
    uint8_t age         = since_right < since_left ? since_right : since_left;
    uint8_t fade_time   = scale8(128, scanner_tail) + 1;        // age at which a column is down to 8 %
    int16_t v           = 255 - ((uint16_t)age * 235) / fade_time;
    hsv.v               = scale8(hsv.v, v < 0 ? 0 : v);
    return hsv;
}

static bool SCANNER(effect_params_t* params) {
    return effect_runner_i(params, &SCANNER_math);
}

#endif // RGB_MATRIX_CUSTOM_EFFECT_IMPLS
