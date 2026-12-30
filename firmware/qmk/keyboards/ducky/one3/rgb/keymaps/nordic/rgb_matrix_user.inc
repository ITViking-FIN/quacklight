// Copyright 2026 ITViking-FIN
// SPDX-License-Identifier: GPL-2.0-or-later
//
// Extra lighting effects for this keymap. They are numbered after QMK's built-in effects.

RGB_MATRIX_EFFECT(PINWHEEL_BLADES)
RGB_MATRIX_EFFECT(BAND_VAL_REVERSE)
RGB_MATRIX_EFFECT(CYCLE_RIGHT_LEFT)
RGB_MATRIX_EFFECT(SCANNER)
RGB_MATRIX_EFFECT(PER_KEY)
RGB_MATRIX_EFFECT(KEYS_BREATHING)
RGB_MATRIX_EFFECT(KEYS_SWEEP)
RGB_MATRIX_EFFECT(KEYS_TWINKLE)
RGB_MATRIX_EFFECT(KEYS_DRIFT)
RGB_MATRIX_EFFECT(TWINKLE_STARS)

#ifdef RGB_MATRIX_CUSTOM_EFFECT_IMPLS

// QMK's "rainbow pinwheels" colours, with three dark blades on each of the two wheels so the
// rotation is easy to see. The blades turn together with the colours.
static bool PINWHEEL_BLADES(effect_params_t* params) {
    RGB_MATRIX_USE_LIMITS(led_min, led_max);

    uint16_t time      = scale16by8(g_rgb_timer, qadd8(rgb_matrix_config.speed / 4, 1)); // never 0: the effect would stand still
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

// A bar of the chosen colour bouncing between the right and left edge. Each column lights fully when
// the bar passes and then fades with time. Settings (keymap.c):
//   scanner_tail    how long the tail is: at 255, when the bar reaches the far edge, the edge it started
//                   from is down to about 8 %.
//   scanner_return  speed of the right-to-left pass (towards Esc), in percent of the left-to-right pass.
// One full there-and-back always takes 256 time steps; the two passes share them out.
extern uint8_t scanner_tail;
extern uint8_t scanner_return;

static int16_t scanner_fade(uint8_t age, uint16_t pass_time) {
    uint16_t fade_time = (pass_time * scanner_tail) / 255 + 1; // age at which a column is down to 8 %
    return 255 - (int16_t)(((uint16_t)age * 235) / fade_time);
}

static hsv_t SCANNER_math(hsv_t hsv, uint8_t i, uint8_t time) {
    uint16_t slow = (256u * scanner_return) / (100u + scanner_return); // duration of the left-to-right pass
    uint16_t fast = 256 - slow;                                        // duration of the right-to-left pass
    uint16_t x    = g_led_config.point[i].x > 224 ? 224 : g_led_config.point[i].x;
    x             = 224 - x;                                           // measure from the right edge

    // the cycle starts at the right edge: right to left during [0, fast), left to right during [fast, 256)
    uint8_t passed_left  = (x * fast) / 224;
    uint8_t passed_right = fast + ((224 - x) * slow) / 224;

    int16_t a = scanner_fade(time - passed_left, fast);
    int16_t b = scanner_fade(time - passed_right, slow);
    int16_t v = a > b ? a : b;
    hsv.v     = scale8(hsv.v, v < 0 ? 0 : v);
    return hsv;
}

static bool SCANNER(effect_params_t* params) {
    return effect_runner_i(params, &SCANNER_math);
}

// Every LED in its own colour, as painted from the PC (per_key_color in keymap.c). The brightness
// setting scales all of them.
extern uint8_t (*const per_key_color)[3];
extern uint8_t per_key_changes; // counts up whenever a colour is painted

static bool PER_KEY(effect_params_t* params) {
    RGB_MATRIX_USE_LIMITS(led_min, led_max);
    uint8_t v = rgb_matrix_config.hsv.v;
    for (uint8_t i = led_min; i < led_max; i++) {
        RGB_MATRIX_TEST_LED_FLAGS();
        rgb_matrix_set_color(i, scale8(per_key_color[i][0], v), scale8(per_key_color[i][1], v), scale8(per_key_color[i][2], v));
    }
    return rgb_matrix_check_finished_leds(led_max);
}

// ---- the painted colours in motion ----------------------------------------------------------

// All of them fade in and out together.
static bool KEYS_BREATHING(effect_params_t* params) {
    RGB_MATRIX_USE_LIMITS(led_min, led_max);
    uint8_t time = scale16by8(g_rgb_timer, qadd8(rgb_matrix_config.speed / 8, 1));
    uint8_t v    = scale8(ease8InOutCubic(sin8(time)), rgb_matrix_config.hsv.v);
    for (uint8_t i = led_min; i < led_max; i++) {
        RGB_MATRIX_TEST_LED_FLAGS();
        rgb_matrix_set_color(i, scale8(per_key_color[i][0], v), scale8(per_key_color[i][1], v), scale8(per_key_color[i][2], v));
    }
    return rgb_matrix_check_finished_leds(led_max);
}

// A bar of light passes from left to right and shows them; behind it they fade over half the keyboard.
static bool KEYS_SWEEP(effect_params_t* params) {
    RGB_MATRIX_USE_LIMITS(led_min, led_max);
    uint8_t time = scale16by8(g_rgb_timer, qadd8(rgb_matrix_config.speed / 4, 1));
    for (uint8_t i = led_min; i < led_max; i++) {
        RGB_MATRIX_TEST_LED_FLAGS();
        uint8_t behind = time - g_led_config.point[i].x, ahead = -behind;
        uint8_t light  = behind < 128 ? 255 - 2 * behind : ahead < 16 ? 255 - 16 * ahead : 0;
        uint8_t v      = scale8(light, rgb_matrix_config.hsv.v);
        rgb_matrix_set_color(i, scale8(per_key_color[i][0], v), scale8(per_key_color[i][1], v), scale8(per_key_color[i][2], v));
    }
    return rgb_matrix_check_finished_leds(led_max);
}

// The two effects below work on a copy, so what was painted stays as it is. The copy is made anew when the
// effect starts and when something is painted meanwhile. (r, g, b for the twinkle, h, s, v for the drift.)
static uint8_t key_copy[RGB_MATRIX_LED_COUNT][3];
static uint8_t key_copy_changes;

// LEDs under one key: the space bar has five, the ISO Enter two. They change colour together.
static uint8_t led_key(uint8_t led) {
    return led > 100 && led <= 104 ? 100 : led == 75 ? 54 : led;
}

#define TWINKLES 12 // keys changing at the same time

// Single keys fade out and come back in a new random colour.
static bool KEYS_TWINKLE(effect_params_t* params) {
    static struct {
        uint8_t  led;
        bool     changed; // has its new colour
        uint32_t start;
    } twinkle[TWINKLES];
    static uint8_t light[TWINKLES];

    if (params->iter == 0) {
        // one twinkle, out and in, takes 4 s at the lowest speed and 0.5 s at the highest
        uint16_t duration = 4000 - scale16by8(3500, rgb_matrix_config.speed);
        bool     fresh    = params->init || key_copy_changes != per_key_changes;
        if (fresh) {
            random16_add_entropy(g_rgb_timer);
            memcpy(key_copy, per_key_color, sizeof(key_copy));
            key_copy_changes = per_key_changes;
        }
        for (uint8_t t = 0; t < TWINKLES; t++) {
            uint32_t age = g_rgb_timer - twinkle[t].start; // "negative", so very large, while it waits for its start
            if (fresh || (age >= duration && age < UINT32_MAX / 2)) {
                bool taken;
                do {
                    twinkle[t].led = led_key(random8_max(RGB_MATRIX_LED_COUNT));
                    taken          = false;
                    for (uint8_t other = 0; other < (fresh ? t : TWINKLES); other++) {
                        if (other != t && twinkle[other].led == twinkle[t].led) taken = true;
                    }
                } while (taken);
                twinkle[t].changed = false;
                twinkle[t].start   = g_rgb_timer + scale16by8(duration, random8());
                age                = UINT32_MAX;
            }
            light[t] = 255;
            if (age < duration) {
                uint8_t phase = (age * 256) / duration;
                light[t]      = ease8InOutCubic(phase < 128 ? 255 - 2 * phase : 2 * (phase - 128) + 1);
                if (phase >= 128 && !twinkle[t].changed) {
                    rgb_t rgb = rgb_matrix_hsv_to_rgb((hsv_t){random8(), random8_min_max(180, 255), 255});
                    for (uint8_t i = 0; i < RGB_MATRIX_LED_COUNT; i++) {
                        if (led_key(i) != twinkle[t].led) continue;
                        key_copy[i][0] = rgb.r;
                        key_copy[i][1] = rgb.g;
                        key_copy[i][2] = rgb.b;
                    }
                    twinkle[t].changed = true;
                }
            }
        }
    }

    RGB_MATRIX_USE_LIMITS(led_min, led_max);
    for (uint8_t i = led_min; i < led_max; i++) {
        RGB_MATRIX_TEST_LED_FLAGS();
        uint8_t v = rgb_matrix_config.hsv.v;
        for (uint8_t t = 0; t < TWINKLES; t++) {
            if (twinkle[t].led == led_key(i)) v = scale8(light[t], v);
        }
        rgb_matrix_set_color(i, scale8(key_copy[i][0], v), scale8(key_copy[i][1], v), scale8(key_copy[i][2], v));
    }
    return rgb_matrix_check_finished_leds(led_max);
}

static void rgb_to_hsv(const uint8_t rgb[3], uint8_t hsv[3]) {
    int16_t r = rgb[0], g = rgb[1], b = rgb[2];
    int16_t high = MAX(r, MAX(g, b)), delta = high - MIN(r, MIN(g, b));
    int16_t hue = 0;
    if (delta > 0) {
        hue = high == r ? 43 * (g - b) / delta : high == g ? 85 + 43 * (b - r) / delta : 171 + 43 * (r - g) / delta;
    }
    hsv[0] = (uint8_t)hue;
    hsv[1] = high > 0 ? 255 * delta / high : 0;
    hsv[2] = high;
}

// Every key moves slowly through the colours, starting from its own.
static bool KEYS_DRIFT(effect_params_t* params) {
    if (params->iter == 0 && (params->init || key_copy_changes != per_key_changes)) {
        for (uint8_t i = 0; i < RGB_MATRIX_LED_COUNT; i++) rgb_to_hsv(per_key_color[i], key_copy[i]);
        key_copy_changes = per_key_changes;
    }
    // once round the colours takes about 130 s at the lowest speed, 15 s in the middle and 8 s at the highest
    uint8_t shift = (g_rgb_timer * (rgb_matrix_config.speed / 4 + 4)) >> 11;

    RGB_MATRIX_USE_LIMITS(led_min, led_max);
    for (uint8_t i = led_min; i < led_max; i++) {
        RGB_MATRIX_TEST_LED_FLAGS();
        rgb_t rgb = rgb_matrix_hsv_to_rgb((hsv_t){key_copy[i][0] + shift, key_copy[i][1], scale8(key_copy[i][2], rgb_matrix_config.hsv.v)});
        rgb_matrix_set_color(i, rgb.r, rgb.g, rgb.b);
    }
    return rgb_matrix_check_finished_leds(led_max);
}

// ---- twinkle stars --------------------------------------------------------------------------

#include "constellations.h"

#define BACKGROUND_STARS 7

extern uint8_t star_interval; // seconds per constellation (keymap.c)

// Constellations, one at a time: fade in, hold, fade out, then another one. A few faint stars twinkle around them.
static bool TWINKLE_STARS(effect_params_t* params) {
    static uint8_t  current, level;
    static uint32_t start;
    static uint8_t  background[BACKGROUND_STARS];

    if (params->iter == 0) {
        uint32_t interval = star_interval * 1000UL;
        uint32_t age      = g_rgb_timer - start;
        if (params->init || age >= interval) {
            if (params->init) {
                random16_add_entropy(g_rgb_timer);
                current = random8_max(CONSTELLATION_COUNT);
            } else {
                uint8_t next = random8_max(CONSTELLATION_COUNT - 1); // any but the current one
                current      = next >= current ? next + 1 : next;
            }
            start = g_rgb_timer;
            age   = 0;
            for (uint8_t b = 0; b < BACKGROUND_STARS; b++) background[b] = random8_max(RGB_MATRIX_LED_COUNT);
        }
        // a fade takes 4 s at the lowest speed and 0.5 s at the highest, but always leaves time to hold
        uint32_t fade = 4000 - scale16by8(3500, rgb_matrix_config.speed);
        if (fade > interval * 2 / 5) fade = interval * 2 / 5;
        uint32_t edge = MIN(age, interval - age); // time since the start or until the end, whichever is nearer
        level         = edge >= fade ? 255 : ease8InOutCubic(edge * 255 / fade);
    }

    RGB_MATRIX_USE_LIMITS(led_min, led_max);
    const constellation_t* c = &constellations[current];
    uint8_t                v = scale8(level, rgb_matrix_config.hsv.v);
    for (uint8_t i = led_min; i < led_max; i++) {
        RGB_MATRIX_TEST_LED_FLAGS();
        uint8_t r = 0, g = 0, b = 0;
        for (uint8_t n = 0; n < BACKGROUND_STARS; n++) {
            if (background[n] == i) r = g = b = scale8(4 + scale8(sin8(g_rgb_timer / (6 + n) + n * 37), 10), v);
        }
        for (uint8_t n = 0; n < c->count; n++) {
            if (c->stars[n].led != i) continue;
            const uint8_t* tint  = star_tints[c->stars[n].tint];
            uint8_t        light = scale8(c->stars[n].light, v);
            r                    = scale8(tint[0], light);
            g                    = scale8(tint[1], light);
            b                    = scale8(tint[2], light);
        }
        rgb_matrix_set_color(i, r, g, b);
    }
    return rgb_matrix_check_finished_leds(led_max);
}

#endif // RGB_MATRIX_CUSTOM_EFFECT_IMPLS
