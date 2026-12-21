;; A first slice of an own runtime for WebAssembly.
;; Heap blocks: [size:u32][mark:u32][payload...]. A payload pointer is block + 8.
;; Roots live on a small shadow stack. Marking is conservative: every payload
;; word is treated as a possible pointer.

(module
  (memory (export "memory") 2)

  (global $heap_start i32 (i32.const 1024))
  (global $bump (mut i32) (i32.const 1024))
  (global $free (mut i32) (i32.const 0))
  (global $sp (mut i32) (i32.const 0))
  (global $collections (mut i32) (i32.const 0))
  (global $allocations (mut i32) (i32.const 0))

  (func $heap_end (result i32)
    (i32.mul (memory.size) (i32.const 65536)))

  ;; ---------- roots ----------

  (func (export "push_root") (param $ptr i32)
    (i32.store
      (i32.add (i32.const 256) (i32.mul (global.get $sp) (i32.const 4)))
      (local.get $ptr))
    (global.set $sp (i32.add (global.get $sp) (i32.const 1))))

  (func (export "pop_root")
    (global.set $sp (i32.sub (global.get $sp) (i32.const 1))))

  (func (export "clear_roots")
    (global.set $sp (i32.const 0)))

  (func (export "root_count") (result i32) (global.get $sp))
  (func (export "collections") (result i32) (global.get $collections))
  (func (export "allocations") (result i32) (global.get $allocations))
  (func (export "bump") (result i32) (global.get $bump))
  (func (export "free_head") (result i32) (global.get $free))

  ;; ---------- collector ----------

  (func $mark (param $ptr i32)
    (local $p i32) (local $end i32) (local $q i32)
    ;; A payload pointer is a block start plus the 8 byte header.
    (if (i32.or
          (i32.lt_u (local.get $ptr) (i32.add (global.get $heap_start) (i32.const 8)))
          (i32.ge_u (local.get $ptr) (global.get $bump)))
      (then (return)))

    (local.set $p (global.get $heap_start))
    (block $found
      (loop $scan
        (br_if $found (i32.ge_u (local.get $p) (global.get $bump)))
        (if (i32.eq (i32.add (local.get $p) (i32.const 8)) (local.get $ptr))
          (then
            (if (i32.eq (i32.load (i32.add (local.get $p) (i32.const 4))) (i32.const 1))
              (then (return)))
            (i32.store (i32.add (local.get $p) (i32.const 4)) (i32.const 1))
            (local.set $q (i32.add (local.get $p) (i32.const 8)))
            (local.set $end (i32.add (local.get $p) (i32.load (local.get $p))))
            (block $words_done
              (loop $words
                (br_if $words_done
                  (i32.gt_u (i32.add (local.get $q) (i32.const 4)) (local.get $end)))
                (call $mark (i32.load (local.get $q)))
                (local.set $q (i32.add (local.get $q) (i32.const 4)))
                (br $words)))
            (return)))
        (local.set $p (i32.add (local.get $p) (i32.load (local.get $p))))
        (br $scan))))

  (func $gc (export "gc")
    (local $p i32) (local $size i32) (local $i i32)
    (global.set $collections (i32.add (global.get $collections) (i32.const 1)))

    ;; clear every mark
    (local.set $p (global.get $heap_start))
    (block $clear_done
      (loop $clear
        (br_if $clear_done (i32.ge_u (local.get $p) (global.get $bump)))
        (i32.store (i32.add (local.get $p) (i32.const 4)) (i32.const 0))
        (local.set $p (i32.add (local.get $p) (i32.load (local.get $p))))
        (br $clear)))

    ;; mark from the root stack
    (local.set $i (i32.const 0))
    (block $roots_done
      (loop $roots
        (br_if $roots_done (i32.ge_u (local.get $i) (global.get $sp)))
        (call $mark
          (i32.load (i32.add (i32.const 256) (i32.mul (local.get $i) (i32.const 4)))))
        (local.set $i (i32.add (local.get $i) (i32.const 1)))
        (br $roots)))

    ;; sweep into the free list
    (global.set $free (i32.const 0))
    (local.set $p (global.get $heap_start))
    (block $sweep_done
      (loop $sweep
        (br_if $sweep_done (i32.ge_u (local.get $p) (global.get $bump)))
        (local.set $size (i32.load (local.get $p)))
        (if (i32.eqz (i32.load (i32.add (local.get $p) (i32.const 4))))
          (then
            (i32.store (i32.add (local.get $p) (i32.const 8)) (global.get $free))
            (global.set $free (local.get $p))))
        (local.set $p (i32.add (local.get $p) (local.get $size)))
        (br $sweep))))

  ;; ---------- allocator ----------

  (func $alloc (export "alloc") (param $size i32) (result i32)
    (local $total i32) (local $prev i32) (local $cur i32) (local $next i32)
    (local $ptr i32) (local $tries i32)

    (local.set $total
      (i32.add
        (i32.and (i32.add (local.get $size) (i32.const 7)) (i32.const -8))
        (i32.const 8)))
    (local.set $tries (i32.const 0))

    (block $give_up
      (loop $retry
        ;; first fit in the free list
        (local.set $prev (i32.const -1))
        (local.set $cur (global.get $free))
        (block $no_fit
          (loop $fit
            (br_if $no_fit (i32.eqz (local.get $cur)))
            (if (i32.ge_u (i32.load (local.get $cur)) (local.get $total))
              (then
                (local.set $next (i32.load (i32.add (local.get $cur) (i32.const 8))))
                (if (i32.eq (local.get $prev) (i32.const -1))
                  (then (global.set $free (local.get $next)))
                  (else
                    (i32.store (i32.add (local.get $prev) (i32.const 8)) (local.get $next))))
                (i32.store (i32.add (local.get $cur) (i32.const 4)) (i32.const 0))
                (global.set $allocations (i32.add (global.get $allocations) (i32.const 1)))
                (return (i32.add (local.get $cur) (i32.const 8)))))
            (local.set $prev (local.get $cur))
            (local.set $cur (i32.load (i32.add (local.get $cur) (i32.const 8))))
            (br $fit)))

        ;; bump
        (if (i32.le_u (i32.add (global.get $bump) (local.get $total)) (call $heap_end))
          (then
            (local.set $ptr (global.get $bump))
            (i32.store (local.get $ptr) (local.get $total))
            (i32.store (i32.add (local.get $ptr) (i32.const 4)) (i32.const 0))
            (global.set $bump (i32.add (global.get $bump) (local.get $total)))
            (global.set $allocations (i32.add (global.get $allocations) (i32.const 1)))
            (return (i32.add (local.get $ptr) (i32.const 8)))))

        ;; collect once, then grow
        (if (i32.eqz (local.get $tries))
          (then
            (local.set $tries (i32.const 1))
            (call $gc)
            (br $retry)))

        (if (i32.eq (memory.grow (i32.const 1)) (i32.const -1))
          (then (unreachable)))
        (br $retry)))
    (unreachable))

  ;; ---------- tiny corelib: strings ----------

  (func $string_new (export "string_new") (param $len i32) (result i32)
    (local $ptr i32)
    (local.set $ptr (call $alloc (i32.add (local.get $len) (i32.const 4))))
    (i32.store (local.get $ptr) (local.get $len))
    (local.get $ptr))

  (func $string_len (export "string_len") (param $ptr i32) (result i32)
    (i32.load (local.get $ptr)))

  (func $string_data (export "string_data") (param $ptr i32) (result i32)
    (i32.add (local.get $ptr) (i32.const 4)))

  (func $string_set (export "string_set") (param $ptr i32) (param $index i32) (param $byte i32)
    (i32.store8
      (i32.add (i32.add (local.get $ptr) (i32.const 4)) (local.get $index))
      (local.get $byte)))

  (func $string_get (export "string_get") (param $ptr i32) (param $index i32) (result i32)
    (i32.load8_u
      (i32.add (i32.add (local.get $ptr) (i32.const 4)) (local.get $index))))

  (func $string_concat (export "string_concat") (param $a i32) (param $b i32) (result i32)
    (local $len_a i32) (local $len_b i32) (local $out i32) (local $i i32)
    (local.set $len_a (call $string_len (local.get $a)))
    (local.set $len_b (call $string_len (local.get $b)))
    (local.set $out (call $string_new (i32.add (local.get $len_a) (local.get $len_b))))

    (local.set $i (i32.const 0))
    (block $a_done
      (loop $a
        (br_if $a_done (i32.ge_u (local.get $i) (local.get $len_a)))
        (call $string_set (local.get $out) (local.get $i)
          (call $string_get (local.get $a) (local.get $i)))
        (local.set $i (i32.add (local.get $i) (i32.const 1)))
        (br $a)))

    (local.set $i (i32.const 0))
    (block $b_done
      (loop $b
        (br_if $b_done (i32.ge_u (local.get $i) (local.get $len_b)))
        (call $string_set (local.get $out)
          (i32.add (local.get $len_a) (local.get $i))
          (call $string_get (local.get $b) (local.get $i)))
        (local.set $i (i32.add (local.get $i) (i32.const 1)))
        (br $b)))

    (local.get $out))

  ;; ---------- objects and arrays ----------

  ;; A zeroed block of the given size. A reused block keeps its old bytes, so
  ;; every byte is cleared here.
  (func $object_new (export "object_new") (param $size i32) (result i32)
    (local $ptr i32) (local $i i32)
    (local.set $ptr (call $alloc (local.get $size)))
    (local.set $i (i32.const 0))
    (block $done
      (loop $zero
        (br_if $done (i32.ge_u (local.get $i) (local.get $size)))
        (i32.store8 (i32.add (local.get $ptr) (local.get $i)) (i32.const 0))
        (local.set $i (i32.add (local.get $i) (i32.const 1)))
        (br $zero)))
    (local.get $ptr))

  ;; A string copied from bytes in memory, which is how ldstr makes one.
  (func $string_from (export "string_from") (param $src i32) (param $len i32) (result i32)
    (local $out i32) (local $i i32)
    (local.set $out (call $string_new (local.get $len)))
    (local.set $i (i32.const 0))
    (block $done
      (loop $copy
        (br_if $done (i32.ge_u (local.get $i) (local.get $len)))
        (call $string_set (local.get $out) (local.get $i)
          (i32.load8_u (i32.add (local.get $src) (local.get $i))))
        (local.set $i (i32.add (local.get $i) (i32.const 1)))
        (br $copy)))
    (local.get $out))

  ;; An int array: the length at offset 0, then one 4 byte element each.
  (func $array_new (export "array_new") (param $len i32) (result i32)
    (local $ptr i32)
    (local.set $ptr (call $object_new
      (i32.add (i32.const 4) (i32.mul (local.get $len) (i32.const 4)))))
    (i32.store (local.get $ptr) (local.get $len))
    (local.get $ptr))
)
