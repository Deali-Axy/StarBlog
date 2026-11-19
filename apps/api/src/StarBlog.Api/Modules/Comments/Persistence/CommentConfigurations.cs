using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StarBlog.Api.Modules.Comments.Domain;

namespace StarBlog.Api.Modules.Comments.Persistence;

/// <summary>评论映射。不建立对 Post 的外键，跨模块只通过 PostId 引用。</summary>
public sealed class CommentConfiguration : IEntityTypeConfiguration<Comment> {
    public void Configure(EntityTypeBuilder<Comment> builder) {
        builder.ToTable("comment");
        builder.HasKey(comment => comment.Id);
        builder.Property(comment => comment.Id).HasMaxLength(32);
        builder.Property(comment => comment.PostId).HasMaxLength(32).IsRequired();
        builder.Property(comment => comment.ThreadRootId).HasMaxLength(32).IsRequired().HasDefaultValue("");
        builder.Property(comment => comment.DisplayName).HasMaxLength(64).IsRequired().HasDefaultValue("匿名");
        builder.Property(comment => comment.ContactEmail).HasMaxLength(256);
        builder.Property(comment => comment.Url).HasMaxLength(512);
        builder.Property(comment => comment.UserId).HasMaxLength(32);
        builder.Property(comment => comment.AuthorKind).HasMaxLength(16).IsRequired().HasDefaultValue(CommentAuthorKinds.Guest);
        builder.Property(comment => comment.Content).IsRequired();
        builder.HasIndex(comment => comment.PostId);
        builder.HasIndex(comment => new { comment.PostId, comment.Visible });
        builder.HasIndex(comment => new { comment.PostId, comment.ThreadRootId, comment.CreatedTime });
        builder.HasOne(comment => comment.Parent)
            .WithMany(comment => comment.Replies)
            .HasForeignKey(comment => comment.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(comment => comment.AnonymousUser)
            .WithMany()
            .HasForeignKey(comment => comment.AnonymousUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

/// <summary>遗留匿名用户映射，邮箱唯一。发表路径不再写入。</summary>
public sealed class AnonymousUserConfiguration : IEntityTypeConfiguration<AnonymousUser> {
    public void Configure(EntityTypeBuilder<AnonymousUser> builder) {
        builder.ToTable("anonymous_user");
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id).HasMaxLength(32);
        builder.Property(user => user.Name).HasMaxLength(128).IsRequired();
        builder.Property(user => user.Email).HasMaxLength(256).IsRequired();
        builder.HasIndex(user => user.Email).IsUnique();
    }
}

/// <summary>回复通知订阅；Email 规范化后唯一。</summary>
public sealed class CommentNotificationSubscriptionConfiguration : IEntityTypeConfiguration<CommentNotificationSubscription> {
    public void Configure(EntityTypeBuilder<CommentNotificationSubscription> builder) {
        builder.ToTable("comment_notification_subscription");
        builder.HasKey(subscription => subscription.Email);
        builder.Property(subscription => subscription.Email).HasMaxLength(256).IsRequired();
        builder.Property(subscription => subscription.ConfirmToken).HasMaxLength(64).IsRequired();
        builder.HasIndex(subscription => subscription.ConfirmToken).IsUnique();
    }
}
